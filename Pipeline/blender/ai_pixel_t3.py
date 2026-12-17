# -*- coding: utf-8 -*-
"""
2026-12-17 Phase 2 AIの形の試し（車1台）：新しいデザインのスマートトポロジーの版（Meshy T3 Preview。「新エ」）を取り込み、
見える穴をふさぎ、試し3の色にして、車輪を4つの別の部品に分ける（回る軸＝測った中心）
（指示：Docs/指示_Phase2_AIの形の試し_車_スマートトポロジーの版を取り込んで車輪を回す_20261217.md）。
ai_pixel_paid.py を写して作った、新しい名前のスクリプト（ai_pixel_paid.py・ai_pixel_split.py・ai_pixel.py とその出力は変えない。ai_pixel.py の関数は読み込んで使う）。

  1. 取り込みと確かめ：ai_pixel_paid.py と同じ（向き 前 +Y、長さ 4.781m、頂点をまとめ、法線は角度 36° で付け直す）。車輪は、離れたかたまりから直接測る
  2. 形の直し（GLB は読むだけ。取り込んだ形を直す）：
     a. 右前の車輪の奥の、ねじれてつながった面 6枚 → 左側の同じ所を左右に写した 4枚
     b. タイヤとホイールの縁のすき間（4本）→ 2つの縁を、面積が最小になる三角形の帯でつなぐ
     c. 小さい穴 → 縁の頂点だけで三角形にする
     d. 外から（124方向、2cm おきの視線）裏だけが見える面 → 裏側の面を足す
  3. 展開：ai_pixel_paid.py と同じ（1m＝64ドット、開き直し 10回まで）。色は、1ドットを 4×4 の点で、同じ面の同じ位置から直接写す（形を減らしていないので、視線で焼かない）
  4. 役割：色と位置（ai_pixel.classify）に、形で分かる物を足す：窓の板＝窓、ホイールの部品＝金属、タイヤの部品＝暗ければタイヤ・明るければ金属、車体＝タイヤにしない
  5. 色の直し：窓の板を同じ暗さに、後ろのライトの色みを赤1つに、文字に見える模様を、まわりの色で埋める（MARKS の箱）
  6. 試し3の色：ai_pixel_paid.py と同じ数字（組ごとにならす〔同じ強さで、車の上で近い点と平均する〕→ 明暗 ×0.7 → 塗装 10段・ほか 5段）
  7. 車体と車輪4本に分けて FBX へ（Body、Wheel_FL・FR・RL・RR。車輪の原点＝測った中心、軸＝X）。回したときの食い込みと、軸のずれを測る
決まり：色の絵だけ使う（金属とざらつき・凹凸〔法線〕の絵は使わない）。

使い方（PixelCityLab のフォルダから）：
  blender --background --factory-startup --python Pipeline/blender/ai_pixel_t3.py -- --stage T3 --glb <GLB> \
    --fbx <FBX> --texdir <絵のフォルダ> --name Sport01_AI_NewE --report <JSON> --stagedir <確かめの画像のフォルダ> [--dump <npz>]
"""
import os, sys, math, json, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
import ai_pixel as AP          # --stage T3 なので、ai_pixel の塊A・塊B は動かない（関数だけ使う）
L = AP.L
A = AP.A
R = AP.R
R["script"] = "ai_pixel_t3.py"
NAME = A.get("name", "Sport01_AI_NewE")
STAGEDIR = A.get("stagedir")
R["name"] = NAME
t0 = time.time()
RI = AP.RI; ROLE_NAMES = AP.ROLE_NAMES; NB4 = AP.NB4
LENGTH = AP.LENGTH
BASE_RGB = None   # 色の絵（取り込んだあとに入れる）

# ★試し3と同じ色の組（ai_pixel_split.py の T2G をそのまま写した）
T2G = [
    dict(name="塗装", roles=["Paint"], k=10, contrast=0.70, blur=2),
    dict(name="窓", roles=["Glass"], k=5, contrast=0.70, blur=2),
    dict(name="黒い樹脂", roles=["Trim", "Bumper", "Under"], k=5, contrast=0.70, blur=2),
    dict(name="タイヤ", roles=["Wheel"], k=5, contrast=0.70, blur=2),
    dict(name="灯り（赤）", roles=["Light"], red=True, k=5, contrast=0.70, blur=1),
    dict(name="灯り（白）", roles=["Light"], red=False, k=5, contrast=0.70, blur=1),
    dict(name="金属（ホイール・めっき）", roles=["Chrome", "Rim", "Brake"], k=5, contrast=0.70, blur=1),
]
BAND_Q = (1.0, 99.0)


# ---------------------------------------------------------------- 1. 取り込みと確かめ（ai_pixel_paid.py と同じ）
def import_glb():
    L.reset_scene()
    bpy.ops.import_scene.gltf(filepath=AP.GLB)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    assert len(meshes) == 1, "メッシュが1つでない：%d" % len(meshes)
    ob = meshes[0]
    for o in list(bpy.context.scene.objects):
        if o != ob:
            bpy.data.objects.remove(o)
    ob.parent = None
    ob.data.transform(ob.matrix_world); ob.matrix_world = Matrix.Identity(4)
    ob.name = "AI_Orig"; ob.data.name = "AI_Orig"
    me = ob.data
    co0 = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get("co", co0); co0 = co0.reshape(-1, 3)
    R["glb_in_blender"] = {"verts": len(co0), "tris": len(me.polygons), "uv_layers": [u.name for u in me.uv_layers],
                           "min": co0.min(0).round(4).tolist(), "max": co0.max(0).round(4).tolist()}
    # 絵（色・金属とざらつき・凹凸）
    mat = me.materials[0]
    imgs = {}
    for l in mat.node_tree.links:
        fn, tn = l.from_node, l.to_node
        if fn.type != 'TEX_IMAGE' or fn.image is None:
            continue
        if tn.type == 'BSDF_PRINCIPLED' and l.to_socket.name == "Base Color":
            imgs["色"] = fn.image
        elif tn.type == 'SEPARATE_COLOR':
            imgs["金属とざらつき"] = fn.image
        elif tn.type == 'NORMAL_MAP':
            imgs["凹凸（法線）"] = fn.image
    R["images"] = {k: {"size": list(v.size), "format": v.file_format} for k, v in imgs.items()}
    base = imgs["色"]
    # 向き：長い向きを Y に（★ア・イは X が長い → Z のまわりに 90°。ウは Y が長い）
    ext = co0.max(0) - co0.min(0)
    rot = 0.0 if ext[1] > ext[0] else 90.0
    me.transform(Matrix.Rotation(math.radians(rot), 4, 'Z'))
    co = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    mn, mx = co.min(0), co.max(0)
    s = LENGTH / (mx[1] - mn[1])
    me.transform(Matrix.Scale(s, 4))
    me.transform(Matrix.Translation(Vector((-(mn[0] + mx[0]) / 2 * s, -(mn[1] + mx[1]) / 2 * s, -mn[2] * s))))
    # 前と後ろ：赤・橙の面（尾灯）が後ろ（−Y）に来るように（★色の絵で、面の中心の色を見る）
    F = AP.face_arrays(ob)
    rgb = AP.image_rgb(base)
    col = AP.sample(rgb, F["uv"].mean(1))
    h, sat, v = AP.hsv(col)
    red = ((h < 40) | (h > 335)) & (sat > 0.45) & (v > 0.25)
    ys = F["cen"][red, 1]; wa = F["area"][red]
    red_y = float((ys * wa).sum() / max(wa.sum(), 1e-9)) if red.any() else 0.0
    turned = red_y > 0
    if turned:
        me.transform(Matrix.Rotation(math.pi, 4, 'Z'))
        rot += 180.0
    R["orient"] = {"rot_z_deg": rot, "red_faces": int(red.sum()), "red_area_mean_y_before_turn": round(red_y, 3), "turned_180": bool(turned)}
    # UV の継ぎ目で分かれた頂点をまとめる（UV は面の角ごとに残る）。GLB の法線は捨て、角度で付け直す
    bm = bmesh.new(); bm.from_mesh(me)
    nv = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6)
    bm.to_mesh(me); bm.free()
    if me.has_custom_normals:
        with bpy.context.temp_override(object=ob, active_object=ob):
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
    L.smooth_by_angle(ob, AP.SMOOTH)
    me.update()
    co = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    mn, mx = co.min(0), co.max(0)
    low = co[co[:, 2] < 0.85]
    R["scale"] = round(s, 5)
    R["merged_verts"] = [nv, len(me.vertices)]
    R["dims_m"] = {"length": round(float(mx[1] - mn[1]), 4), "width": round(float(mx[0] - mn[0]), 4), "height": round(float(mx[2] - mn[2]), 4),
                   "width_below_0_85m": round(float(low[:, 0].max() - low[:, 0].min()), 4)}
    L.log("向き %.0f°、倍率 %.4f、大きさ" % (rot, s), R["dims_m"], "頂点 %d → %d、三角形 %d" % (nv, len(me.vertices), len(me.polygons)))
    return ob, base, imgs


def tri_arrays(ob):
    me = ob.data; nf = len(me.polygons)
    tri = np.zeros(nf * 3, dtype=np.int64); me.polygons.foreach_get("vertices", tri); tri = tri.reshape(nf, 3)
    co = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    return tri, co


def comp_labels(nv, ed):
    lab = np.arange(nv, dtype=np.int64)
    a, b = ed[:, 0], ed[:, 1]
    for it in range(1000):
        la, lb = lab[a], lab[b]
        if not (la != lb).any():
            break
        assert it < 999, "かたまりの数え方が収まらない"
        m = np.minimum(la, lb)
        np.minimum.at(lab, la, m); np.minimum.at(lab, lb, m)
        for _ in range(64):
            nl = lab[lab]
            if (nl == lab).all():
                break
            lab = nl
    return lab


def checks(ob):
    t1 = time.time()
    me = ob.data
    tri, co = tri_arrays(ob)
    nv, nf = len(co), len(tri)
    out = {"tris": nf, "verts": nv}
    # 辺：面の数（穴＝1、3枚以上＝2より多い）と、向きの食い違い（同じ辺を、2つの面が同じ向きにたどる＝裏返った面）
    ne = len(me.edges)
    le = np.zeros(len(me.loops), dtype=np.int64); me.loops.foreach_get("edge_index", le)
    lv = np.zeros(len(me.loops), dtype=np.int64); me.loops.foreach_get("vertex_index", lv)
    ev = np.zeros(ne * 2, dtype=np.int64); me.edges.foreach_get("vertices", ev); ev = ev.reshape(-1, 2)
    cnt = np.bincount(le, minlength=ne)
    order = np.argsort(le, kind="stable"); les = le[order]; lvs = lv[order]
    first = np.searchsorted(les, np.arange(ne))
    e2 = np.where(cnt == 2)[0]
    flipped_e = int((lvs[first[e2]] == lvs[first[e2] + 1]).sum())
    open_e = np.where(cnt == 1)[0]
    # 穴の数（開いた辺のつながり）
    holes = 0
    if len(open_e):
        oe = ev[open_e]; uv_, inv = np.unique(oe.ravel(), return_inverse=True)
        lab = comp_labels(len(uv_), inv.reshape(-1, 2))
        holes = int(len(np.unique(lab)))
    out.update({"open_edges": int(len(open_e)), "holes": holes, "nonmanifold_edges": int((cnt > 2).sum()), "loose_edges": int((cnt == 0).sum()),
                "flipped_edges": flipped_e})
    # 体積（負なら内向き）
    P = co[tri]
    vol = float((P[:, 0] * np.cross(P[:, 1], P[:, 2])).sum() / 6.0)
    out["volume_m3"] = round(vol, 4)
    # 面積・角度（極端に細い三角形）
    e_a = P[:, 1] - P[:, 0]; e_b = P[:, 2] - P[:, 1]; e_c = P[:, 0] - P[:, 2]
    area = 0.5 * np.linalg.norm(np.cross(e_a, -e_c), axis=1)
    la_, lb_, lc_ = np.linalg.norm(e_a, axis=1), np.linalg.norm(e_b, axis=1), np.linalg.norm(e_c, axis=1)
    def ang(u, v, nu, nv_):
        return np.degrees(np.arccos(np.clip((u * v).sum(1) / np.maximum(nu * nv_, 1e-15), -1, 1)))
    a0 = ang(e_a, -e_c, la_, lc_); a1 = ang(-e_a, e_b, la_, lb_); a2 = 180.0 - a0 - a1
    amin = np.minimum(np.minimum(a0, a1), a2)
    out.update({"zero_area_tris": int((area < 1e-10).sum()), "thin_under_1deg": int((amin < 1.0).sum()), "thin_under_5deg": int((amin < 5.0).sum()),
                "thin_under_5deg_pct": round(float((amin < 5.0).mean() * 100), 2),
                "edge_len_mm": {"p05": round(float(np.percentile(np.r_[la_, lb_, lc_], 5) * 1000), 1), "median": round(float(np.median(np.r_[la_, lb_, lc_]) * 1000), 1),
                                "p95": round(float(np.percentile(np.r_[la_, lb_, lc_], 95) * 1000), 1)}})
    # 重なった面：同じ3つの頂点の面、互いに突き抜ける三角形（頂点を共有しない組）
    st = np.sort(tri, 1)
    out["duplicate_faces"] = int(nf - len(np.unique(st, axis=0)))
    t2 = time.time()
    bvh = BVHTree.FromPolygons(co.tolist(), tri.tolist(), all_triangles=True)
    pairs = np.array(bvh.overlap(bvh), dtype=np.int64).reshape(-1, 2)
    if len(pairs):
        pairs = pairs[pairs[:, 0] < pairs[:, 1]]
        share = (tri[pairs[:, 0]][:, :, None] == tri[pairs[:, 1]][:, None, :]).any((1, 2))
        pairs = pairs[~share]
    out["intersecting_tri_pairs"] = int(len(pairs))
    out["intersecting_tris"] = int(len(np.unique(pairs))) if len(pairs) else 0
    if len(pairs):
        cen = P.mean(1)[np.unique(pairs)]
        out["intersect_where"] = AP.cells(cen, np.ones(len(cen)), size=0.4, top=6)
    out["overlap_s"] = round(time.time() - t2, 1)
    # つながっていない面のかたまり
    lab = comp_labels(nv, ev)
    roots, vcount = np.unique(lab, return_counts=True)
    flab = lab[tri[:, 0]]
    comps = []
    for r_ in roots[np.argsort(-vcount)]:
        vm = lab == r_
        c = co[vm]; ntri = int((flab == r_).sum())
        comps.append({"tris": ntri, "verts": int(vm.sum()), "min": c.min(0).round(3).tolist(), "max": c.max(0).round(3).tolist()})
    out["components"] = len(comps)
    out["components_list"] = comps[:12]
    out["seconds"] = round(time.time() - t1, 1)
    return out, bvh, tri, co, lab, ev


def bottom_report(bvh, wheels):
    """★車の底：外枠の下から上へ光線（10cm おき、車輪の円柱の所は除く）。当たる割合と、当たった面が下を向く割合。"""
    hit = down = tot = 0; zs = []
    for x in np.arange(-0.70, 0.701, 0.10):
        for y in np.arange(-1.90, 1.901, 0.10):
            skip = False
            for w in wheels:
                if w and abs(y - w["y"]) < w["r"] + 0.05 and (w["abs_x"][0] - 0.1) <= abs(x):
                    skip = True
            if skip:
                continue
            tot += 1
            loc, nor, idx, d = bvh.ray_cast(Vector((x, y, -1.0)), Vector((0, 0, 1)), 5.0)
            if loc is not None:
                hit += 1; zs.append(loc.z)
                if nor.z < 0:
                    down += 1
    return {"rays": tot, "hit_pct": round(hit / max(tot, 1) * 100, 1), "hit_facing_down_pct": round(down / max(tot, 1) * 100, 1),
            "hit_z_m": {"p10": round(float(np.percentile(zs, 10)), 3), "median": round(float(np.median(zs)), 3), "p90": round(float(np.percentile(zs, 90)), 3)} if zs else None}


# ---------------------------------------------------------------- 2. 部品を見分ける（車輪・窓の板）
WHEEL_KEYS = ("FL", "FR", "RL", "RR")   # 前左・前右・後ろ左・後ろ右（−X が左）
WHEEL_JA = {"FL": "左前", "FR": "右前", "RL": "左後ろ", "RR": "右後ろ"}


def edge_components(bm):
    """辺でつながる面のまとまり（頂点だけでつながる所は、別にする）。"""
    comp = np.full(len(bm.faces), -1, dtype=np.int64); n = 0
    for f in bm.faces:
        if comp[f.index] >= 0:
            continue
        st = [f]; comp[f.index] = n
        while st:
            x = st.pop()
            for e in x.edges:
                for g in e.link_faces:
                    if comp[g.index] < 0:
                        comp[g.index] = n; st.append(g)
        n += 1
    return comp


def fit_circle(Q):
    s = np.linalg.lstsq(np.c_[2 * Q, np.ones(len(Q))], (Q ** 2).sum(1), rcond=None)[0]
    return s[:2], math.sqrt(s[2] + s[0] ** 2 + s[1] ** 2)


def tag_parts(ob):
    """面ごとの部品の番号（面の属性 part）：0 車体、1〜4 車輪のタイヤの部品（WHEEL_KEYS の順）、11〜14 ホイールの部品、20〜 窓の板。
    ★車輪：頂点でつながるかたまりのうち、三角形 1,000〜2,000 で、地面に付く（z の最小 < 2cm）物。その中で、辺でつながる部品のうち、外の半径がいちばん大きい物＝タイヤ、ほか＝ホイール。
    ★窓の板：車体のかたまりの中で、辺では車体とつながらない、暗い（明るさの中央値 < 0.20）、0.05㎡ より広い、z > 0.9m の部品。"""
    me = ob.data
    tri, co = tri_arrays(ob)
    ev = np.zeros(len(me.edges) * 2, dtype=np.int64); me.edges.foreach_get("vertices", ev); lab = comp_labels(len(co), ev.reshape(-1, 2))
    flab = lab[tri[:, 0]]
    F = AP.face_arrays(ob)
    lum = AP.luma(AP.sample(BASE_RGB, F["uv"].mean(1)))
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    ec = edge_components(bm)
    part = np.zeros(len(tri), dtype=np.int64)
    wheels = []
    for l_, n in zip(*np.unique(flab, return_counts=True)):
        P = co[lab == l_]
        if 1000 <= n <= 2000 and P[:, 2].min() < 0.02:
            k = ("F" if P[:, 1].mean() > 0 else "R") + ("R" if P[:, 0].mean() > 0 else "L")
            wheels.append(k); wi = WHEEL_KEYS.index(k)
            rmax = {}
            for c in np.unique(ec[flab == l_]):
                q = co[tri[ec == c]].reshape(-1, 3); rmax[c] = (q[:, 1].max() - q[:, 1].min()) / 2
            big = max(rmax.values())
            for c in rmax:
                part[ec == c] = (1 if rmax[c] > big * 0.95 else 11) + wi
    assert sorted(wheels) == sorted(WHEEL_KEYS), "車輪のかたまりが4つでない：%s" % wheels
    panes = []
    for c in np.unique(ec):
        m = ec == c
        if part[m].any():
            continue
        q = co[tri[m]].reshape(-1, 3); ar = float(F["area"][m].sum())
        if ar > 0.05 and q[:, 2].min() > 0.9 and float(np.median(lum[m])) < 0.20:
            nn = (F["nrm"][m] * F["area"][m][:, None]).sum(0)
            nm = ("前の窓" if nn[1] > 0 else "後ろの窓") if abs(nn[0]) < 0.3 * abs(nn[2]) else ("右" if nn[0] > 0 else "左") + "の横の窓"
            panes.append({"id": 20 + len(panes), "name": nm, "tris": int(m.sum()), "area_m2": round(ar, 3), "y": [round(float(q[:, 1].min()), 2), round(float(q[:, 1].max()), 2)],
                          "luma_median": round(float(np.median(lum[m])), 3)})
            part[m] = panes[-1]["id"]
    lay = bm.faces.layers.int.get("part") or bm.faces.layers.int.new("part")
    for f in bm.faces:
        f[lay] = int(part[f.index])
    bm.to_mesh(me); bm.free()
    R["panes"] = panes
    L.log("窓の板：", [(p["name"], p["tris"], p["luma_median"]) for p in panes])
    return panes


def get_part(ob):
    a = np.zeros(len(ob.data.polygons), dtype=np.int32); ob.data.attributes["part"].data.foreach_get("value", a); return a.astype(np.int64)


def measure_wheels(ob):
    """車輪ごとに：タイヤの外の円（半径が最大の 97% 以上の頂点）を最小二乗で合わせた中心と半径、左右の幅、ホイールの外の縁の円の中心のずれ。"""
    tri, co = tri_arrays(ob); part = get_part(ob)
    out = []
    for wi, k in enumerate(WHEEL_KEYS):
        tv = np.unique(tri[part == 1 + wi]); rv = np.unique(tri[part == 11 + wi])
        P = co[tv]; c = np.array([(P[:, 1].min() + P[:, 1].max()) / 2, (P[:, 2].min() + P[:, 2].max()) / 2])
        for _ in range(30):
            r_ = np.hypot(P[:, 1] - c[0], P[:, 2] - c[1]); m = r_ > r_.max() * 0.97
            c2, rad = fit_circle(P[m][:, 1:])
            done = np.abs(c2 - c).max() < 1e-7
            c = c2
            if done:
                break
        r_ = np.hypot(P[:, 1] - c[0], P[:, 2] - c[1]); m = r_ > r_.max() * 0.97
        Q = co[rv]; rq = np.hypot(Q[:, 1] - c[0], Q[:, 2] - c[1]); mq = rq > rq.max() * 0.97
        cr, rr = fit_circle(Q[mq][:, 1:])
        ax = np.abs(co[np.unique(np.r_[tv, rv])][:, 0])
        sx = -1 if k[1] == "L" else 1
        out.append({"key": k, "name": WHEEL_JA[k], "x": round(float(sx * (ax.min() + ax.max()) / 2), 4), "y": round(float(c[0]), 4), "z": round(float(c[1]), 4), "r": round(float(rad), 4),
                    "abs_x": [round(float(ax.min()), 4), round(float(ax.max()), 4)], "tread_pts": int(m.sum()), "tread_r_min_max": [round(float(r_[m].min()), 4), round(float(r_[m].max()), 4)],
                    "ground_z": round(float(P[:, 2].min()), 4), "rim_center_offset_mm": [round(float((cr[0] - c[0]) * 1000), 1), round(float((cr[1] - c[1]) * 1000), 1)], "rim_r": round(float(rr), 4),
                    "tris": int(((part == 1 + wi) | (part == 11 + wi)).sum())})
    return out


# ---------------------------------------------------------------- 3. 形の直し
def boundary_loops(bm):
    """開いた辺の輪（面の扇をたどるので、1つの頂点で2つの輪が触れていても、分けて数える）。面をたどる向きの順。"""
    def nxt(loop):
        l = loop.link_loop_next
        while not l.edge.is_boundary:
            l = l.link_loop_radial_next.link_loop_next
        return l
    seen = set(); out = []
    for e in bm.edges:
        if e.is_boundary and e.index not in seen:
            l0 = e.link_loops[0]; l = l0; pts = []
            for _ in range(100000):
                seen.add(l.edge.index); pts.append(l); l = nxt(l)
                if l == l0:
                    break
            out.append(pts)
    return out


def loop_info(lp):
    P = np.array([tuple(l.vert.co) for l in lp]); Q = np.roll(P, -1, 0); c = P.mean(0)
    n = 0.5 * np.cross(P - c, Q - c).sum(0)
    return {"n": len(lp), "per": float(np.linalg.norm(Q - P, axis=1).sum()), "area": float(np.linalg.norm(n)), "nrm": n / max(1e-12, np.linalg.norm(n)), "c": c, "P": P}


def stitch(Pa, Pb):
    """2つの輪（同じ向きに回る。座標）を、面積の和が最小になる三角形の帯でつなぐ（動的計画法）。(種類, i, i+1, j, j+1) の列：種類 A＝a を進める、B＝b を進める。"""
    d = np.linalg.norm(Pa[:, None] - Pb[None], axis=2); ia, ib = np.unravel_index(d.argmin(), d.shape)
    na, nb = len(Pa), len(Pb)
    a = np.roll(Pa, -ia, 0); b = np.roll(Pb, -ib, 0); a = np.r_[a, a[:1]]; b = np.r_[b, b[:1]]

    def ar(p, q, r):
        return 0.5 * np.linalg.norm(np.cross(q - p, r - p)) + 1e-4 * (np.linalg.norm(q - r) + np.linalg.norm(p - r))
    C = np.full((na + 1, nb + 1), np.inf); C[0, 0] = 0; W = np.zeros((na + 1, nb + 1), dtype=np.int8)
    for i in range(na + 1):
        for j in range(nb + 1):
            if i > 0:
                v = C[i - 1, j] + ar(a[i - 1], a[i], b[j])
                if v < C[i, j]:
                    C[i, j] = v; W[i, j] = 1
            if j > 0:
                v = C[i, j - 1] + ar(b[j - 1], b[j], a[i])
                if v < C[i, j]:
                    C[i, j] = v; W[i, j] = 2
    seq = []; i, j = na, nb
    while i or j:
        if W[i, j] == 1:
            i -= 1; seq.append(("A", i, j))
        else:
            j -= 1; seq.append(("B", i, j))
    return [(k, (i + ia) % na, (i + 1 + ia) % na, (j + ib) % nb, (j + 1 + ib) % nb) for k, i, j in reversed(seq)]


VIEW_DIRS = [(yaw, pitch) for pitch in (0, 10, 20, 35, 55) for yaw in range(0, 360, 15)] + [(yaw, 85) for yaw in (0, 90, 180, 270)]


def back_hits(ob, step=0.02):
    """外から（VIEW_DIRS の 124方向。真横〜上 85°。下からは見ない）step おきの平行な視線を当て、最初に当たった面が裏向きの回数（面ごと）と、視線の数・当たった数。"""
    tri, co = tri_arrays(ob)
    bvh = BVHTree.FromPolygons(co.tolist(), tri.tolist(), all_triangles=True)
    cnt = {}; n = hit = 0
    for yaw, pitch in VIEW_DIRS:
        a_, p = math.radians(yaw), math.radians(pitch)
        d = np.array([math.sin(a_) * math.cos(p), math.cos(a_) * math.cos(p), math.sin(p)])
        u = np.array([math.cos(a_), -math.sin(a_), 0.0]); v = np.cross(u, d)
        pu, pv = co @ u, co @ v; D = Vector(-d); o0 = d * 6.0
        for s in np.arange(pu.min(), pu.max(), step):
            os_ = o0 + u * s
            for t in np.arange(pv.min(), pv.max(), step):
                n += 1
                loc, nor, i, dist = bvh.ray_cast(Vector(os_ + v * t), D)
                if loc is not None:
                    hit += 1
                    if nor.dot(D) > 0:
                        cnt[i] = cnt.get(i, 0) + 1
    return cnt, n, hit


def part_name(p):
    return "車体" if p == 0 else ("車輪" if p < 20 else "窓の板")


def repair(ob):
    """形の直し。したことを R["repair"] に残す。"""
    rec = {}; me = ob.data
    t1 = time.time()
    part = get_part(ob); cnt0, n0, h0 = back_hits(ob)
    by = {}
    for f, c in cnt0.items():
        by[part_name(part[f])] = by.get(part_name(part[f]), 0) + c
    rec["seen_back_before"] = {"rays": n0, "hit": h0, "back": int(sum(cnt0.values())), "faces": len(cnt0), "by_part": by, "directions": len(VIEW_DIRS), "step_m": 0.02}
    bm = bmesh.new(); bm.from_mesh(me)
    uvl = bm.loops.layers.uv.active; lay = bm.faces.layers.int["part"]
    bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); bm.edges.ensure_lookup_table()

    def flipped_edges(b):
        return sum(1 for e in b.edges if len(e.link_loops) == 2 and e.link_loops[0].vert == e.link_loops[1].vert)
    rec["open_edges_before"] = sum(e.is_boundary for e in bm.edges)
    rec["loops_before"] = len(boundary_loops(bm))
    rec["flipped_edges_before"] = flipped_edges(bm)
    vco = np.array([tuple(v.co) for v in bm.verts])

    def vert_at(p, tol=0.004):
        d = np.linalg.norm(vco - np.array(p), axis=1); i = int(np.argmin(d)); assert d[i] < tol, "頂点が見つからない：%s（%.4f）" % (p, d[i])
        return bm.verts[i]

    def new_face(vs, uv, part_id, uvs=None):
        if len(set(vs)) < 3:
            return None
        ar = (vs[1].co - vs[0].co).cross(vs[2].co - vs[0].co).length * 0.5
        if ar < 1e-8 or bm.faces.get(vs) is not None:
            return None
        f = bm.faces.new(vs); f.smooth = True; f[lay] = part_id; f.material_index = 0
        for i, l in enumerate(f.loops):
            l[uvl].uv = uvs[i] if uvs else uv
        return f

    # a. ★右前の車輪の奥（内側の壁の下と床）の、ねじれてつながった面 6枚 → 左側を左右に写した 4枚（前の中央の頂点と壁の頂点がつながり、壁が抜けて床の裏が見えていた）
    Av, Bv, Cv, Dv, Ev, Pv, Qv = [vert_at(p) for p in ((-0.001, 2.391, 0.180), (0.585, 1.807, 0.161), (0.585, 1.825, 0.264), (0.585, 1.019, 0.215), (0.585, 1.024, 0.173), (0.218, 2.374, 0.180), (0.291, 2.362, 0.180))]
    old = [bm.faces.get(t) for t in ((Qv, Bv, Ev), (Pv, Qv, Ev), (Pv, Ev, Bv), (Av, Bv, Cv), (Av, Cv, Dv), (Av, Dv, Ev))]
    assert all(old), "ねじれた面が、思っていた形でない"
    new = []
    for vs in ((Av, Bv, Ev), (Pv, Qv, Bv), (Bv, Cv, Dv), (Bv, Dv, Ev)):
        mir = [vert_at((-v.co.x, v.co.y, v.co.z), 0.006) for v in vs]
        mf = bm.faces.get(mir); assert mf is not None, "左側に、写す元の面がない"
        new.append((vs, [next(l[uvl].uv.copy() for l in mf.loops if l.vert == m) for m in mir]))
    bmesh.ops.delete(bm, geom=old, context='FACES_ONLY')
    loose = [e for e in bm.edges if not e.link_faces]
    n_new = sum(new_face(vs, None, 0, uvs) is not None for vs, uvs in new)
    bmesh.ops.delete(bm, geom=[e for e in loose if e.is_valid and not e.link_faces], context='EDGES')
    rec["twisted"] = {"removed": 6, "added": n_new, "where": "右前の車輪の奥の壁の下（x 0.585、y 1.02〜1.83、z 0.16〜0.26）と、床"}

    # b. タイヤとホイールの縁のすき間：ホイールの外の縁と、タイヤの穴の縁を組にして、帯でつなぐ
    def edge_uv(lp):
        """縁に付く面の色の中央値にいちばん近い色の面の、UV の中心（足した面に、その色を1色で塗る）。"""
        fs = list({l.face for l in lp}); uc = np.array([np.mean([tuple(l[uvl].uv) for l in f.loops], axis=0) for f in fs])
        c = AP.sample(BASE_RGB, uc); i = int(np.argmin(((c - np.median(c, 0)) ** 2).sum(1)))
        return Vector(uc[i]), c[i]
    bm.edges.index_update(); lps = boundary_loops(bm); inf = [loop_info(l) for l in lps]; todo = []
    for wi, k in enumerate(WHEEL_KEYS):
        side = -1 if k[1] == "L" else 1
        big = [i for i, l in enumerate(lps) if l[0].face[lay] in (1 + wi, 11 + wi) and inf[i]["area"] > 0.15 and abs(inf[i]["c"][0]) > 0.85]
        rim = [i for i in big if inf[i]["nrm"][0] * side > 0]; tyre = [i for i in big if inf[i]["nrm"][0] * side < 0]
        assert len(rim) == 1 and len(tyre) == 1, "ホイールとタイヤの縁が1つずつでない：%s %s %s" % (k, rim, tyre)
        todo.append(("車輪 " + WHEEL_JA[k], lps[rim[0]], lps[tyre[0]], 11 + wi))
    # ★前と後ろの窓の板は、まわりの穴より約2cm 大きく、重なって穴を覆っているので、縁はつながない（1回つないだら、帯が板から突き出て、裏だけが見える視線が 860 → 2,191 に増えた）
    todo = [(nm, [l.vert for l in la], [l.vert for l in lb][::-1], pid, edge_uv(la)) for nm, la, lb, pid in todo]
    rec["gaps"] = []
    for nm, va, vb, pid, (uv, c) in todo:
        Pa = np.array([tuple(v.co) for v in va]); Pb = np.array([tuple(v.co) for v in vb])
        n = 0; ar = 0.0
        for kind, i0, i1, j0, j1 in stitch(Pa, Pb):
            f = new_face((va[i1], va[i0], vb[j0]) if kind == "A" else (vb[j0], vb[j1], va[i0]), uv, pid)
            if f is not None:
                n += 1; ar += f.calc_area()
        S0, S1 = Pb, np.roll(Pb, -1, 0); E = S1 - S0   # すき間の幅：板の縁の頂点から、まわりの縁（線分）までの距離
        gap = []
        for q in Pa:
            u = np.clip(((q - S0) * E).sum(1) / np.maximum((E ** 2).sum(1), 1e-12), 0, 1); gap.append(np.linalg.norm(S0 + u[:, None] * E - q, axis=1).min())
        rec["gaps"].append({"where": nm, "added": n, "area_cm2": round(ar * 1e4, 1), "gap_mm_median_max": [round(float(np.median(gap)) * 1000, 1), round(float(max(gap)) * 1000, 1)], "color": "#%02X%02X%02X" % tuple(int(round(x * 255)) for x in c)})

    # c. 小さい穴：まわり 35cm 未満・面積 0.5cm² 以上 60cm² 未満の輪（輪そのものが、小さい板の外の縁の物は除く）
    bm.edges.index_update(); rec["small"] = []
    for lp in boundary_loops(bm):
        I = loop_info(lp); fs = {l.face for l in lp}
        isolated = all(all(g in fs for e in f.edges for g in e.link_faces) for f in fs)
        if I["per"] < 0.35 and 0.5e-4 < I["area"] < 6e-3 and not isolated:
            uv, c = edge_uv(lp); vs = [l.vert for l in lp][::-1]; pid = lp[0].face[lay]; before = len(bm.faces)
            idx = list(range(len(vs)))
            while len(idx) >= 3:   # 耳を、面積の小さい順に切る
                best = min(range(len(idx)), key=lambda q: (vs[idx[q]].co - vs[idx[q - 1]].co).cross(vs[idx[(q + 1) % len(idx)]].co - vs[idx[q - 1]].co).length)
                new_face((vs[idx[best - 1]], vs[idx[best]], vs[idx[(best + 1) % len(idx)]]), uv, pid); idx.pop(best)
            rec["small"].append({"part": part_name(pid), "at": I["c"].round(3).tolist(), "edges": I["n"], "area_cm2": round(I["area"] * 1e4, 1), "added": len(bm.faces) - before})
    bm.to_mesh(me); bm.free(); me.update()

    # d. 裏だけが見える面：同じ面の裏側（向きを逆に、0.5mm 後ろ）を足す
    rec["backfaces"] = []
    for rnd in range(3):
        cnt, n1, h1 = back_hits(ob); part = get_part(ob); F_ = AP.face_arrays(ob)
        r_ = {"round": rnd, "back_rays": int(sum(cnt.values())), "faces": len(cnt), "parts": sorted({part_name(part[f]) for f in cnt})}
        if cnt:
            r_["where"] = AP.cells(F_["cen"][list(cnt)], np.array(list(cnt.values()), dtype=float), size=0.2, top=8)
        rec["backfaces"].append(r_)
        if not cnt or rnd == 2:
            break
        bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); uvl = bm.loops.layers.uv.active; lay = bm.faces.layers.int["part"]
        vm = {}; src_f = {i: bm.faces[i] for i in cnt}
        for i in cnt:
            f = src_f[i]; q = []
            for l in f.loops:
                k = l.vert.index
                if k not in vm:
                    vm[k] = bm.verts.new(l.vert.co - Vector(F_["nrm"][i]) * 0.0005)
                q.append((vm[k], l[uvl].uv.copy()))
            q = q[::-1]
            g = bm.faces.new([v for v, _ in q]); g.smooth = True; g[lay] = f[lay]; g.material_index = 0
            for l, (_, uv) in zip(g.loops, q):
                l[uvl].uv = uv
        r_["added"] = len(cnt)
        bm.to_mesh(me); bm.free(); me.update()
    bm = bmesh.new(); bm.from_mesh(me); lay = bm.faces.layers.int["part"]
    rec["open_edges_after"] = sum(e.is_boundary for e in bm.edges)
    rec["flipped_edges_after"] = flipped_edges(bm)
    rec["open_loops_after"] = []
    for l in boundary_loops(bm):
        i = loop_info(l); rec["open_loops_after"].append({"part": part_name(l[0].face[lay]), "edges": i["n"], "per_m": round(i["per"], 2), "area_cm2": round(i["area"] * 1e4, 1), "at": i["c"].round(2).tolist()})
    bm.free()
    L.smooth_by_angle(ob, AP.SMOOTH); me.update()
    rec["seconds"] = round(time.time() - t1, 1)
    rec["tris_after"] = len(me.polygons)
    R["repair"] = rec
    L.log("形の直し：", json.dumps({k: v for k, v in rec.items() if k != "open_loops_after"}, ensure_ascii=False))


def well_report(ob, wheels):
    """車輪を外した所（車体だけ）：車輪の外の面の円の中から、車体の中へ向かう視線（真横・前後へ 30°・上から 20°）を 1cm おきに当て、表に当たる・裏に当たる・何にも当たらない（抜ける）を数える。deep＝表に当たったが |x| < 0.3m（車体の中が見えている）。"""
    tri, co = tri_arrays(ob); part = get_part(ob); idx = np.where((part == 0) | (part >= 20))[0]
    bvh = BVHTree.FromPolygons(co.tolist(), tri[idx].tolist(), all_triangles=True)
    out = []
    for w in wheels:
        sx = 1 if w["key"][1] == "R" else -1; rec = {"name": w["name"], "rays": 0, "front": 0, "back": 0, "miss": 0, "miss_side_max_z": 0.0, "deep": 0}; bad = []
        for yaw, pitch in ((0, 0), (30, 0), (-30, 0), (0, 20)):
            d = Vector((-sx * math.cos(math.radians(yaw)) * math.cos(math.radians(pitch)), math.sin(math.radians(yaw)) * math.cos(math.radians(pitch)), -math.sin(math.radians(pitch))))
            for a_ in np.arange(-w["r"], w["r"], 0.01):
                for b_ in np.arange(-w["r"], w["r"], 0.01):
                    if a_ * a_ + b_ * b_ > w["r"] ** 2:
                        continue
                    rec["rays"] += 1
                    loc, nor, i, dist = bvh.ray_cast(Vector((sx * (w["abs_x"][1] + 0.01), w["y"] + a_, w["z"] + b_)), d)
                    if loc is None:
                        rec["miss"] += 1   # 真横の視線で抜ける所の、いちばん高い z（車体の下の縁より低ければ、車の下が見えているだけ）
                        if yaw == 0 and pitch == 0:
                            rec["miss_side_max_z"] = round(max(rec["miss_side_max_z"], float(w["z"] + b_)), 3)
                    elif nor.dot(d) > 0:
                        rec["back"] += 1; bad.append(tuple(loc))
                    else:
                        rec["front"] += 1; rec["deep"] += int(abs(loc.x) < 0.3)
        if bad:
            b = np.array(bad); rec["back_where"] = [b.min(0).round(2).tolist(), b.max(0).round(2).tolist()]
        out.append(rec)
    return out


def motion_report(ob, wheels):
    """回したときの食い込み：車輪を軸のまわりに1周させた形（|x| 5mm ごとの最大の半径）の中に、車体の面の点（5mm おき）が入る深さ。止まっているときの、車輪と車体の突き抜ける三角形の組も数える。"""
    tri, co = tri_arrays(ob); part = get_part(ob); out = []
    body = np.where((part == 0) | (part >= 20))[0]

    def sample_tris(ids, step=0.005):
        pts = []; own = []
        for i in ids:
            a_, b_, c_ = co[tri[i]]
            n = max(1, int(math.ceil(max(np.linalg.norm(b_ - a_), np.linalg.norm(c_ - a_), np.linalg.norm(c_ - b_)) / step)))
            u, v = np.meshgrid(np.arange(n + 1) / n, np.arange(n + 1) / n); m = u + v <= 1.0001
            p = a_ + u[m][:, None] * (b_ - a_) + v[m][:, None] * (c_ - a_); pts.append(p); own.append(np.full(len(p), i))
        return np.concatenate(pts), np.concatenate(own)
    P = co[tri]
    for wi, w in enumerate(wheels):
        sx = 1 if w["key"][1] == "R" else -1; mine = (part == 1 + wi) | (part == 11 + wi)
        wp, _ = sample_tris(np.where(mine)[0])
        ax = wp[:, 0] * sx; rr = np.hypot(wp[:, 1] - w["y"], wp[:, 2] - w["z"])
        x0 = ax.min(); nb = int((ax.max() - x0) / 0.005) + 1; prof = np.zeros(nb); np.maximum.at(prof, ((ax - x0) / 0.005).astype(int), rr)
        near = [i for i in body if (P[i][:, 0] * sx).max() > x0 and (P[i][:, 0] * sx).min() < ax.max() and P[i][:, 1].max() > w["y"] - 0.5 and P[i][:, 1].min() < w["y"] + 0.5 and P[i][:, 2].min() < w["z"] + 0.5]
        bp, bo = sample_tris(near)
        bx = bp[:, 0] * sx; b = np.floor((bx - x0) / 0.005).astype(int); ok = (b >= 0) & (b < nb)
        rb = np.hypot(bp[:, 1] - w["y"], bp[:, 2] - w["z"])
        dep = np.where(ok, prof[np.clip(b, 0, nb - 1)] - rb, -9.0); inside = dep > 0
        rec = {"name": w["name"], "sweep_r_max": round(float(prof.max()), 4), "x_range": [round(float(x0), 3), round(float(ax.max()), 3)], "penetrating_points": int(inside.sum()), "max_depth_mm": round(float(max(0.0, dep.max())) * 1000, 1),
               "min_radial_gap_mm": None if inside.any() else round(float(-dep[ok].max()) * 1000, 1)}
        if inside.any():
            q = bp[inside]; rec["where"] = {"abs_x": [round(float((q[:, 0] * sx).min()), 3), round(float((q[:, 0] * sx).max()), 3)], "y": [round(float(q[:, 1].min()), 3), round(float(q[:, 1].max()), 3)], "z": [round(float(q[:, 2].min()), 3), round(float(q[:, 2].max()), 3)]}
            rec["body_tris"] = int(len(np.unique(bo[inside])))
        ta = BVHTree.FromPolygons(co.tolist(), tri[mine].tolist(), all_triangles=True); tb = BVHTree.FromPolygons(co.tolist(), tri[body].tolist(), all_triangles=True)
        rec["static_intersecting_pairs"] = len(ta.overlap(tb))
        out.append(rec)
    return out


# ---------------------------------------------------------------- 4. 展開（ai_pixel_paid.py と同じ。形は減らさない）
def build_lite(ob):
    lite = ob.copy(); lite.data = ob.data.copy(); lite.name = "AI_Pix"; lite.data.name = "AI_Pix"
    bpy.context.scene.collection.objects.link(lite)
    while lite.data.uv_layers:
        lite.data.uv_layers.remove(lite.data.uv_layers[0])
    lite.data.materials.clear()
    L.triangulate(lite); L.smooth_by_angle(lite, AP.SMOOTH); lite.data.update()
    R["check_lite"] = AP.topo_check(lite)
    L.log("軽い形：", R["check_lite"])
    lite.data.materials.append(L.ensure_material("Bake"))
    R["face_class_changed"] = AP.smooth_face_classes(lite, AP.CL_UV["class_smooth"])
    L.mark_seams(lite, AP.CL_UV["seam_deg"])
    R["uv_rounds"] = AP.unwrap_even(lite, AP.CL_UV["rounds"], AP.CL_UV["spread"])
    W, H, uvrec = L.layout_uv([lite], 64)
    R["uv_lite"] = {k: (round(v, 4) if isinstance(v, float) else v) for k, v in uvrec.items()}
    R["dens_lite"] = density(lite, W, H)
    R["uv_overlap"] = atlas_overlap(lite, W, H)
    L.log("展開：%d×%d、島 %d" % (W, H, uvrec["islands"]), R["dens_lite"], "重なり", R["uv_overlap"])
    return lite, W, H


def density(o, W, H):
    F = AP.face_arrays(o)
    ok = F["area"] > 1e-8
    dens = np.sqrt(F["uva"][ok] * W * H / F["area"][ok]); w8 = F["area"][ok]
    o_ = np.argsort(dens); c_ = np.cumsum(w8[o_]); c_ /= c_[-1]
    q = lambda p: round(float(dens[o_][min(len(o_) - 1, np.searchsorted(c_, p))]), 1)
    bad = np.abs(dens / 64 - 1) > 0.5
    cen = F["cen"][ok]
    return {"min": round(float(dens.min()), 1), "p05": q(0.05), "median": q(0.5), "p95": q(0.95), "max": round(float(dens.max()), 1),
            "outside_10pct_area_pct": round(float(w8[np.abs(dens - 64) > 6.4].sum() / w8.sum() * 100), 2),
            "zero_area_tris": int((~ok).sum()),
            "off_50pct_tris": int(bad.sum()), "off_50pct_area_cm2": round(float(w8[bad].sum() * 1e4), 1),
            "off_50pct_biggest": [{"area_cm2": round(float(w8[i] * 1e4), 1), "dens": round(float(dens[i]), 1), "at": cen[i].round(2).tolist()} for i in np.where(bad)[0][np.argsort(-w8[bad])][:6]]}


# ★展開の直し（新しい3つの版にそろえて使う。試し3では使っていない）：島の中に、1m あたりのドットが島の平均から ±50% を超えて外れる三角形（2cm² 以上）があれば、
# その島を「外れが多い」として、切って開き直す（unwrap_even の、外れの多い島を切る手順に乗せる）。Meshy の形の細い三角形が、展開で潰れて、1つのドットの色で塗られたため
_spread0 = AP._spread


def raster_overlap(u, scale):
    """三角形（UV の点 u：n×3×2）を、scale 倍した格子（1目＝1ドット）の目の中心で塗り、2つ以上の三角形が塗る目の数と、その三角形の番号を返す。"""
    p = u * scale
    lo = np.floor(p.min((0, 1))).astype(int); hi = np.ceil(p.max((0, 1))).astype(int)
    Wg, Hg = hi - lo + 1
    if Wg * Hg > 4e7:
        return 0, set()
    owner = np.full((Hg, Wg), -1, dtype=np.int64)
    bad = set(); nbad = 0
    for i in range(len(p)):
        t = p[i] - lo
        x0, y0 = np.floor(t.min(0)).astype(int); x1, y1 = np.ceil(t.max(0)).astype(int)
        if x1 <= x0 or y1 <= y0:
            continue
        xs = np.arange(x0, x1) + 0.5; ys = np.arange(y0, y1) + 0.5
        X, Y = np.meshgrid(xs, ys)
        a, b, c = t
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-12:
            continue
        l1 = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Y - c[1])) / d
        l2 = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Y - c[1])) / d
        l3 = 1 - l1 - l2
        ins = (l1 > 1e-6) & (l2 > 1e-6) & (l3 > 1e-6)
        if not ins.any():
            continue
        sub = owner[y0:y1, x0:x1]
        hit = ins & (sub >= 0)
        if hit.any():
            nbad += int(hit.sum()); bad.add(i); bad.update(int(v) for v in np.unique(sub[hit]))
        sub[ins] = i
    return nbad, bad


def _spread_bad(U, area, faces):
    s = _spread0(U, area, faces)
    u = U[faces]
    sa = 0.5 * np.abs((u[:, 1, 0] - u[:, 0, 0]) * (u[:, 2, 1] - u[:, 0, 1]) - (u[:, 2, 0] - u[:, 0, 0]) * (u[:, 1, 1] - u[:, 0, 1]))
    a = area[faces]
    if sa.sum() <= 1e-12:
        return s
    r = np.sqrt(sa / np.maximum(a, 1e-12)); rbar = math.sqrt(sa.sum() / max(a.sum(), 1e-12))
    if ((np.abs(r / rbar - 1) > 0.5) & (a > 2e-4)).any():
        s += 1.0
    # ★島の中の重なり（島が折れて、自分の上に重なる）：1m＝64ドットの格子で、2つの三角形が塗る目があれば、外れが多い島とする
    if len(faces) >= 6:
        nbad, _ = raster_overlap(u, 64.0 / rbar)
        if nbad > 0:
            s += 1.0
    return s


def atlas_overlap(o, W, H):
    """仕上がった絵の上で、2つ以上の三角形が塗るドットの数と、その三角形の場所。"""
    F = AP.face_arrays(o)
    nbad, bad = raster_overlap(F["uv"], np.array([W, H], dtype=np.float64))
    bad = np.array(sorted(bad), dtype=np.int64)
    return {"px": nbad, "tris": int(len(bad)), "area_cm2": round(float(F["area"][bad].sum() * 1e4), 1) if len(bad) else 0.0,
            "where": AP.cells(F["cen"][bad], F["area"][bad], size=0.3, top=6) if len(bad) else []}


if A.get("uv_bad_split", "1") == "1":
    AP._spread = _spread_bad
AP.CL_UV["rounds"] = int(A.get("uv_rounds", "10"))   # ★開き直しの回数（試し3は 4。外れの多い島が残らないように 10 まで）


# ---------------------------------------------------------------- 5. 役割（色と位置＋形）と、色の直し
def raster_faces(o, W, H, ss):
    """絵の点（1ドットを ss×ss）ごとの、面の番号（−1＝どの面でもない）。"""
    F = AP.face_arrays(o); W4, H4 = W * ss, H * ss
    own = np.full((H4, W4), -1, dtype=np.int32); uv = F["uv"] * np.array([W4, H4])
    for i in range(len(uv)):
        t = uv[i]; x0, y0 = np.floor(t.min(0)).astype(int); x1, y1 = np.ceil(t.max(0)).astype(int) + 1
        x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, W4), min(y1, H4)
        if x1 <= x0 or y1 <= y0:
            continue
        X, Y = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5); a, b, c = t
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-12:
            continue
        l1 = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Y - c[1])) / d; l2 = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Y - c[1])) / d
        m = (l1 > -1e-3) & (l2 > -1e-3) & (l1 + l2 < 1.001)
        own[y0:y1, x0:x1][m] = i
    return own


def classify_parts(rgb4, pos4, own4, part):
    """★役割：色と位置（ai_pixel.classify と同じ）に、形で分かる部品を足す。"""
    role4 = AP.classify(rgb4, pos4, None)
    p4 = np.where(own4 >= 0, part[np.maximum(own4, 0)], 0)
    v = rgb4.max(-1)
    role4 = np.where(p4 >= 20, RI["Glass"], role4)
    role4 = np.where((p4 >= 11) & (p4 < 20), RI["Rim"], role4)
    tyre = (p4 >= 1) & (p4 < 11)
    role4 = np.where(tyre, np.where(v < AP.CL["tyre_v"], RI["Wheel"], RI["Rim"]), role4)
    body = p4 == 0
    role4 = np.where(body & (role4 == RI["Wheel"]), RI["Trim"], np.where(body & (role4 == RI["Rim"]), RI["Chrome"], role4))
    return role4, p4


def transfer(ob, lite, own4, W, H):
    """★色・位置・法線を、絵の点ごとに、同じ面の同じ位置（重心座標）から直接写す（ai_pixel_paid.py は、元の形へ視線を当てて焼いた）。
    この版は形を減らしていない（lite は ob と同じ面・同じ順）ので、視線はいらない。視線で焼くと、3cm 手前から当てるため、近くの別の部品（網・ワイパー・窓の縁）の色が、となりの面に写った。"""
    ss = AP.SS; W4, H4 = W * ss, H * ss; t1 = time.time()
    Fo, Fl = AP.face_arrays(ob), AP.face_arrays(lite)
    assert len(Fo["tri"]) == len(Fl["tri"]) and np.abs(Fo["cen"] - Fl["cen"]).max() < 1e-6, "ob と lite の面の順が違う"
    yy, xx = np.where(own4 >= 0); f = own4[yy, xx]
    uv = Fl["uv"][f] * np.array([W4, H4]); p = np.stack([xx + 0.5, yy + 0.5], 1)
    a, b, c = uv[:, 0], uv[:, 1], uv[:, 2]
    d = (b[:, 1] - c[:, 1]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 1] - c[:, 1]); d = np.where(np.abs(d) < 1e-12, 1e-12, d)
    l1 = ((b[:, 1] - c[:, 1]) * (p[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (p[:, 1] - c[:, 1])) / d
    l2 = ((c[:, 1] - a[:, 1]) * (p[:, 0] - c[:, 0]) + (a[:, 0] - c[:, 0]) * (p[:, 1] - c[:, 1])) / d
    w = np.clip(np.stack([l1, l2, 1 - l1 - l2], 1), 0, 1); w /= w.sum(1, keepdims=True)
    rgb4 = np.zeros((H4, W4, 3), dtype=np.float32); pos4 = np.zeros((H4, W4, 3), dtype=np.float32); n4 = np.zeros((H4, W4, 3), dtype=np.float32)
    rgb4[yy, xx] = AP.sample(BASE_RGB, (Fo["uv"][f] * w[..., None]).sum(1))
    pos4[yy, xx] = (Fo["co"][Fo["tri"][f]] * w[..., None]).sum(1)
    n4[yy, xx] = Fo["nrm"][f]
    nrm = n4.reshape(H, ss, W, ss, 3).sum((1, 3)); nrm /= np.maximum(1e-6, np.linalg.norm(nrm, axis=2, keepdims=True))
    R["transfer_s"] = round(time.time() - t1, 1)
    L.log("色を写した：%.1f 秒（%d×%d、点 %d）" % (R["transfer_s"], W4, H4, len(f)))
    return rgb4, own4 >= 0, pos4, nrm


def blur3d(a, m, it, pos, nrm):
    """★組の中でならす（ai_pixel.masked_blur の 3×3 を it 回と同じ強さ＝ぼけの幅 √(2/3×it) ドット）。絵の上のとなりではなく、車の上で近い点（法線の向きの差 60° 未満）で平均する。
    この版は島が 1,700 ほどと小さく、島の中だけでならすと、網の下の細い暗い線が、三角形の島ごとに広がって、ぎざぎざになったため。"""
    from mathutils.kdtree import KDTree
    px = 1.0 / 64; sg = math.sqrt(2.0 / 3.0 * it) * px; rad = 2.2 * sg
    yy, xx = np.where(m); P = pos[yy, xx]; N = nrm[yy, xx]; C = a[yy, xx]
    kd = KDTree(len(P))
    for i, p in enumerate(P):
        kd.insert(p, i)
    kd.balance(); out = np.empty_like(C)
    for i, p in enumerate(P):
        r = kd.find_range(p, rad); j = np.fromiter((x[1] for x in r), dtype=np.int64, count=len(r)); d = np.fromiter((x[2] for x in r), dtype=np.float64, count=len(r))
        w = np.exp(-0.5 * (d / sg) ** 2) * (N[j] @ N[i] > 0.5); s = w.sum()
        out[i] = (w[:, None] * C[j]).sum(0) / s if s > 1e-9 else C[i]
    res = a.copy(); res[yy, xx] = out
    return res


def roles_and_colors(rgb4, cov4, pos4, W, H, role4):
    """役割（点ごとの role4 の多数決）と、色 col＝多い役割の点だけの平均（試し2・試し3と同じ）。"""
    SS = AP.SS
    role4 = np.where(cov4, role4, -1)
    cnt = np.zeros((H, W, len(ROLE_NAMES)), dtype=np.int32)
    r4 = role4.reshape(H, SS, W, SS)
    for i in range(len(ROLE_NAMES)):
        cnt[..., i] = (r4 == i).sum((1, 3))
    ncov = cnt.sum(-1)
    cov = ncov > 0
    role = np.where(cov, cnt.argmax(-1), -1)
    c4 = rgb4.reshape(H, SS, W, SS, 3)
    cv4 = cov4.reshape(H, SS, W, SS)
    plain = (c4 * cv4[..., None]).sum((1, 3)) / np.maximum(ncov, 1)[..., None]
    sel = (r4 == role[:, None, :, None])
    col = (c4 * sel[..., None]).sum((1, 3)) / np.maximum(sel.sum((1, 3)), 1)[..., None]
    pos = (pos4.reshape(H, SS, W, SS, 3) * cv4[..., None]).sum((1, 3)) / np.maximum(ncov, 1)[..., None]
    for _ in range(2):
        same = np.zeros((H, W), dtype=bool); best = role.copy(); bc = np.zeros((H, W), dtype=np.int32)
        nbs = [np.roll(role, s, a) for (s, a) in NB4]
        for n_ in nbs:
            same |= n_ == role
        for i in range(4):
            c = sum((nbs[j] == nbs[i]).astype(np.int32) for j in range(4))
            okk = (nbs[i] >= 0) & (c > bc)
            best = np.where(okk, nbs[i], best); bc = np.where(okk, c, bc)
        fix = cov & ~same & (bc > 0)
        role = np.where(fix, best, role)
    D8 = ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1))
    n_sm = 0
    for _ in range(2):
        nb8 = np.stack([np.roll(np.roll(role, dy, 0), dx, 1) for dy, dx in D8])
        cnt8 = np.stack([(nb8 == i).sum(0) for i in range(len(ROLE_NAMES))])
        top = cnt8.argmax(0); topn = cnt8.max(0)
        ch = cov & (topn >= 5) & (top != role)
        n_sm += int(ch.sum())
        role = np.where(ch, top, role)
        acc = np.zeros_like(col); nn = np.zeros(role.shape, dtype=np.float32)
        for dy, dx in D8:
            rr_ = np.roll(np.roll(role, dy, 0), dx, 1); cc_ = np.roll(np.roll(col, dy, 0), dx, 1)
            okn = (rr_ == role) & ~np.roll(np.roll(ch, dy, 0), dx, 1)
            acc += cc_ * okn[..., None]; nn += okn
        col = np.where((ch & (nn > 0))[..., None], acc / np.maximum(nn, 1)[..., None], col)
    R["role_smooth_px"] = n_sm
    R["role_px"] = {n_: int((role == RI[n_]).sum()) for n_ in ROLE_NAMES if (role == RI[n_]).any()}
    return role, cov, plain, col, pos


def box(pos, b):
    """b：{"x": (lo, hi), "y": …, "z": …}。"""
    m = np.ones(pos.shape[:2], dtype=bool)
    for k, arr in (("x", pos[..., 0]), ("y", pos[..., 1]), ("z", pos[..., 2])):
        if k in b:
            m &= (arr >= b[k][0]) & (arr <= b[k][1])
    return m


def color_fixes(role, cov, col, pos, nrm, plain, partd):
    """窓の板を同じ暗さに。文字に見える模様（MARKS の箱）を、まわりの色で埋める。"""
    rec = {"windows": [], "marks": []}
    lum = AP.luma(plain)
    # ★窓の板：横の窓の色（中央値）を目標に、板ごとの色を合わせる。板の中の明るさの揺れは、目標の ±10% までに詰める（明るいむらを残さない）
    side = np.isin(partd, [p["id"] for p in R["panes"] if "横" in p["name"]]) & cov
    target = np.median(plain[side], axis=0)
    for p in R["panes"]:
        m = cov & (partd == p["id"])
        med = float(np.median(lum[m])); rel = np.clip((np.maximum(lum, 1e-4) / med) ** 0.5, 0.9, 1.1)
        rec["windows"].append({"name": p["name"], "y": p["y"], "px": int(m.sum()), "before": hexc(np.median(plain[m], 0)), "luma_p05_p50_p95": [round(float(x), 3) for x in np.percentile(lum[m], [5, 50, 95])],
                               "bright_px": int((lum[m] > med * 1.3).sum()), "after": hexc(target)})
        col = np.where(m[..., None], target[None, None, :] * rel[..., None], col)
        role = np.where(m, RI["Glass"], role)
    # ★後ろのライト：色み（明るさで割った色）を、赤いドットの中央値1つにそろえ、明るさは、左右それぞれの中央値の 0.8〜1.2倍に詰める（左のレンズの中の暗い点が、縁の青と混ざった紫の段に入り、字のような形に見えたため）
    h_, s_, _v = AP.hsv(col); red = cov & (role == RI["Light"]) & ((h_ < 30) | (h_ > 330)) & (s_ > 0.35) & (pos[..., 1] < 0)
    lm = np.maximum(AP.luma(col), 1e-4); chroma = np.median(col[red] / lm[red][:, None], axis=0); rec["tail_lamps"] = []
    for nm, sd in (("左", pos[..., 0] < 0), ("右", pos[..., 0] >= 0)):
        m = red & sd; md = float(np.median(lm[m])); l2 = np.clip(lm, 0.8 * md, 1.2 * md)
        rec["tail_lamps"].append({"name": nm, "px": int(m.sum()), "median": hexc(np.median(plain[m], 0)), "clamped_px": int((m & (np.abs(lm - l2) > 1e-6)).sum())})
        col = np.where(m[..., None], np.clip(chroma[None, None, :] * l2[..., None], 0, 1), col)
    for b in MARKS:
        face = np.ones_like(cov)
        if "nrm_y" in b:
            face = (nrm[..., 1] < b["nrm_y"]) if b["nrm_y"] < 0 else (nrm[..., 1] > b["nrm_y"])
        m = cov & face & box(pos, b) & (partd == 0)
        src = cov & face & box(pos, b["ring"]) & (partd == 0) & ~m & (role == RI[b["role"]])
        ref = np.median(col[src], axis=0); rl = float(AP.luma(ref))
        mk = m & ((np.abs(AP.luma(col) - rl) > b["dev"] * rl) | (role != RI[b["role"]])) if b["dev"] > 0 else m
        sat = AP.hsv(col)[1]
        if b.get("only") == "light_gray":     # まわりより明るい、色みの少ないドットだけ（青い塗装は残す）
            mk = m & (AP.luma(col) > rl * (1 + b["dev"])) & (sat < 0.30)
        elif b.get("only") == "blue":         # 青いドットだけ
            mk = m & (sat > 0.30)
        before = hexc(np.median(plain[mk], 0)) if mk.any() else None
        col = np.where(mk[..., None], ref[None, None, :], col); role = np.where(mk, RI[b["role"]], role)
        rec["marks"].append({"name": b["name"], "px": int(mk.sum()), "box_px": int(m.sum()), "ring_px": int(src.sum()), "before": before, "after": hexc(ref), "box": {k: list(b[k]) for k in ("x", "y", "z") if k in b}})
    R["fixes"] = rec
    L.log("色の直し：", json.dumps(rec, ensure_ascii=False))
    return role, col


def hexc(c):
    return "#%02X%02X%02X" % tuple(int(round(float(x) * 255)) for x in np.clip(c, 0, 1))


# ---------------------------------------------------------------- 6. 試し3の色（ai_pixel_paid.py と同じ。ならす所だけ blur3d）
def t2_colors(col, role, cov, pos, nrm, fixed=()):
    H, W = role.shape
    h_, s_, v_ = AP.hsv(col)
    redish = ((h_ < 30) | (h_ > 330)) & (s_ > 0.35)
    fixed_any = np.zeros((H, W), dtype=bool)
    for (m, c, n) in fixed:
        fixed_any |= m
    grp = np.full((H, W), -1, dtype=np.int32)
    for gi, g in enumerate(T2G):
        m = cov & np.isin(role, [RI[n_] for n_ in g["roles"]]) & ~fixed_any
        if "red" in g:
            m &= (redish if g["red"] else ~redish)
        grp[m & (grp < 0)] = gi
    lab = np.full((H, W), -1, dtype=np.int32); pal = []
    R["t2_groups"] = []
    for gi, g in enumerate(T2G):
        m = grp == gi
        if not m.any():
            continue
        cb = blur3d(col, m, g["blur"], pos, nrm)
        Lb = np.maximum(AP.luma(cb), 1e-4)
        Lref = float(np.median(Lb[m]))
        Lc = Lref + (Lb - Lref) * g["contrast"]
        lo, hi = np.percentile(Lc[m], BAND_Q[0]), np.percentile(Lc[m], BAND_Q[1])
        k = g["k"]; step = max((hi - lo) / k, 1e-4)
        band = np.clip(np.floor((Lc - lo) / step), 0, k - 1).astype(np.int32)
        chroma_all = cb / Lb[..., None]
        start = len(pal); used = []
        for j in range(k):
            mj = m & (band == j)
            if not mj.any():
                continue
            ch = np.median(chroma_all[mj], axis=0)
            c = np.clip(ch * (lo + (j + 0.5) * step), 0, 1)
            lab[mj] = len(pal); pal.append(c); used.append(j)
        R["t2_groups"].append({"name": g["name"], "px": int(m.sum()), "Lref": round(Lref, 3), "contrast": g["contrast"], "blur": g["blur"],
                               "band_lo_hi": [round(float(lo), 3), round(float(hi), 3)], "step": round(float(step), 4), "colors": len(used),
                               "palette": [hexc(pal[i]) for i in range(start, len(pal))]})
    names = [g["name"] for g in T2G]
    for (m, c, n) in fixed:
        gi = len(names); names.append(n)
        grp[m & cov] = gi
        lab[m & cov] = len(pal); pal.append(np.clip(c, 0, 1))
        R["t2_groups"].append({"name": n, "px": int((m & cov).sum()), "colors": 1, "palette": [hexc(c)]})
    pal = np.array(pal, dtype=np.float32)
    lab, n_iso = AP.clean_isolated(lab, grp, H, W)
    R["t2_isolated_px"] = n_iso
    res = np.zeros((H, W, 3), dtype=np.float32)
    covf = lab >= 0
    res[covf] = pal[lab[covf]]
    R["t2_colors_used"] = {names[gi]: int(len(np.unique(lab[(grp == gi) & covf]))) for gi in range(len(names)) if ((grp == gi) & covf).any()}
    R["t2_colors_total"] = int(len(np.unique(lab[covf])))
    L.log("試し3の色 色の数：", R["t2_colors_used"], "合わせて", R["t2_colors_total"], "、1画素のかけら", n_iso)
    return res, covf


def lite_face_roles(lite, role, W, H):
    F = AP.face_arrays(lite)
    uvc = F["uv"].mean(1)
    fx = np.clip((uvc[:, 0] * W).astype(int), 0, W - 1); fy = np.clip((uvc[:, 1] * H).astype(int), 0, H - 1)
    frole = role[fy, fx]
    bad = frole < 0
    for i in np.where(bad)[0]:
        rs = [role[np.clip(int(F["uv"][i, k, 1] * H), 0, H - 1), np.clip(int(F["uv"][i, k, 0] * W), 0, W - 1)] for k in range(3)]
        rs = [r_ for r_ in rs if r_ >= 0]
        frole[i] = max(set(rs), key=rs.count) if rs else RI["Paint"]
    return frole


def set_role_materials(o, frole):
    me = o.data
    me.materials.clear()
    for n_ in ROLE_NAMES:
        me.materials.append(L.ensure_material(n_))
    me.polygons.foreach_set("material_index", frole.astype(np.int64))
    me.update()
    return {n_: int((frole == RI[n_]).sum()) for n_ in ROLE_NAMES if (frole == RI[n_]).any()}


def show_texture(path):
    name = os.path.basename(path)
    img = bpy.data.images.get(name) or bpy.data.images.load(path)
    img.reload()
    for n_ in ROLE_NAMES:
        m = L.ensure_material(n_)
        nt = m.node_tree; nt.nodes.clear()
        o3 = nt.nodes.new("ShaderNodeOutputMaterial"); t3 = nt.nodes.new("ShaderNodeTexImage"); t3.image = img; t3.interpolation = 'Closest'
        bs = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(t3.outputs[0], bs.inputs[0]); nt.links.new(bs.outputs[0], o3.inputs[0]); nt.nodes.active = t3


def show_base(ob, base):
    base.colorspace_settings.name = 'sRGB'
    for m in ob.data.materials:
        nt = m.node_tree; nt.nodes.clear()
        o3 = nt.nodes.new("ShaderNodeOutputMaterial"); t3 = nt.nodes.new("ShaderNodeTexImage"); t3.image = base
        bs = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(t3.outputs[0], bs.inputs[0]); nt.links.new(bs.outputs[0], o3.inputs[0]); nt.nodes.active = t3


VIEWS_CHECK = [
    (-35, 20, 7.5, (0, 0, 0.6), 50),         # 斜め前（左の側面）
    (145, 20, 7.5, (0, 0, 0.6), 50),         # 斜め後ろ（右の側面）
    (180, 8, 3.3, (0, -2.0, 0.75), 50),      # 後ろの近く
    (-90, 5, 7.5, (0, 0, 0.6), 50),          # 左の真横
    (0, 8, 4.2, (0, 0, 0.55), 50),           # 正面
    (-90, 0, 2.2, (0, 1.41, 0.36), 50),      # 左前の車輪
]

# ★文字に見える模様の箱（位置 m。焼いた位置と色で測って決めた）。ring＝色を借りる、まわりの箱。dev＝ring の中央値の明るさからこの割合を超えて外れるドットだけ埋める（0＝箱の中を全部）
MARKS = [
    {"name": "トランクの中央の、文字のような印", "role": "Paint", "dev": 0.025, "nrm_y": -0.3, "x": (-0.055, 0.105), "y": (-2.45, -2.20), "z": (0.990, 1.030), "ring": {"x": (-0.20, 0.25), "y": (-2.45, -2.20), "z": (0.955, 1.030)}},
    {"name": "後ろのくぼんだ面の下の、文字が並んだような帯", "role": "Paint", "dev": 0.0, "nrm_y": -0.3, "x": (-0.400, 0.372), "y": (-2.45, -2.10), "z": (0.742, 0.806), "ring": {"x": (-0.38, 0.35), "y": (-2.45, -2.10), "z": (0.822, 0.905)}},
    {"name": "右の前照灯の上の縁の、白い線の模様", "role": "Trim", "dev": 0.3, "only": "light_gray", "x": (0.60, 0.73), "y": (1.90, 2.40), "z": (0.738, 0.780), "ring": {"x": (0.45, 0.80), "y": (1.90, 2.40), "z": (0.58, 0.79)}},
    {"name": "左の前照灯の上の縁の、白い線の模様", "role": "Trim", "dev": 0.3, "only": "light_gray", "x": (-0.70, -0.62), "y": (1.90, 2.40), "z": (0.742, 0.780), "ring": {"x": (-0.80, -0.45), "y": (1.90, 2.40), "z": (0.58, 0.79)}},
    {"name": "右の前と後ろのドアの窓の間の柱の、青い線", "role": "Glass", "dev": 0.3, "only": "blue", "x": (0.55, 0.85), "y": (-0.33, -0.22), "z": (1.000, 1.340), "ring": {"x": (0.55, 0.85), "y": (-0.36, -0.19), "z": (1.000, 1.340)}},
]
# ★黒い樹脂とめっきの境の明るさ（ai_pixel は 0.22）：この版の前のスポイラー・排気管・前照灯の縁の暗い灰（0.20〜0.30）が、2つの組に割れてまだらになったため
AP.CL["dark_v"] = 0.36


# ---------------------------------------------------------------- 7. 部品に分けて書き出す
def split_parts(lite, wheels):
    """車体（Body）と車輪4本（Wheel_FL など。原点＝測った中心）に分ける。"""
    part = get_part(lite); objs = []; rec = []
    for nm, m, c in [("Body", (part == 0) | (part >= 20), None)] + [("Wheel_" + w["key"], (part == 1 + i) | (part == 11 + i), Vector((w["x"], w["y"], w["z"]))) for i, w in enumerate(wheels)]:
        o = lite.copy(); o.data = lite.data.copy(); o.name = nm; o.data.name = nm
        bpy.context.scene.collection.objects.link(o)
        bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if not m[f.index]], context='FACES')
        bm.to_mesh(o.data); bm.free()
        if c is not None:
            o.data.transform(Matrix.Translation(-c)); o.location = c
        o.data.update(); objs.append(o)
        rec.append({"name": nm, "tris": len(o.data.polygons), "origin": [round(x, 4) for x in o.location]})
    R["parts_out"] = rec
    L.log("分けた部品：", rec)
    return objs


# ======================================================================== 本体
def main():
    global BASE_RGB
    ob, base, imgs = import_glb()
    BASE_RGB = AP.image_rgb(base)
    R["orig_tris"] = len(ob.data.polygons)
    tag_parts(ob)
    wheels = measure_wheels(ob)
    R["wheels"] = wheels
    AP.WHEELS = [(float(np.mean([w["y"] for w in wheels if w["key"][0] == e])), float(np.mean([w["z"] for w in wheels if w["key"][0] == e]))) for e in ("F", "R")]
    AP.WHEEL_R = float(np.mean([w["r"] for w in wheels]))
    AP.WHEEL_X = (round(min(w["abs_x"][0] for w in wheels) - 0.08, 3), round(max(w["abs_x"][1] for w in wheels) + 0.08, 3))
    R["classify_wheels"] = {"WHEELS": [[round(a, 3), round(b, 3)] for a, b in AP.WHEELS], "WHEEL_R": round(AP.WHEEL_R, 3), "WHEEL_X": list(AP.WHEEL_X)}
    R["classify_CL"] = dict(AP.CL)
    for w in wheels:
        L.log("車輪：", w)
    chk, bvh, *_ = checks(ob); chk["bottom"] = bottom_report(bvh, wheels); R["check_orig"] = chk
    L.log("確かめ：", {k: v for k, v in chk.items() if k != "components_list"})
    R["well_before"] = well_report(ob, wheels)
    if STAGEDIR:
        os.makedirs(STAGEDIR, exist_ok=True)
        show_base(ob, base); AP.render_views([ob], os.path.join(STAGEDIR, NAME + "_0_glb_views.png"), VIEWS_CHECK)
    repair(ob)
    chk2, *_ = checks(ob); R["check_repaired"] = chk2
    L.log("直したあとの確かめ：", {k: v for k, v in chk2.items() if k not in ("components_list", "intersect_where")})
    R["well_after"] = well_report(ob, wheels)
    L.log("車輪の奥：", R["well_before"], "→", R["well_after"])
    R["motion"] = motion_report(ob, wheels)
    L.log("食い込み：", R["motion"])
    lite, W, H = build_lite(ob)
    part = get_part(lite)
    ss = AP.SS
    own4 = raster_faces(lite, W, H, ss)
    rgb4, cov4, pos4, nrm = transfer(ob, lite, own4, W, H)
    role4, p4 = classify_parts(rgb4, pos4, own4, part)
    role, cov, plain, col, pos = roles_and_colors(rgb4, cov4, pos4, W, H, role4)
    pr = np.sort(np.where(own4 >= 0, p4, -1).reshape(H, ss, W, ss).transpose(0, 2, 1, 3).reshape(H, W, -1), axis=2)   # 部品の番号（ドットごと。覆われた点の、中央の値）
    ncov = (pr >= 0).sum(-1)
    partd = np.take_along_axis(pr, np.clip(ss * ss - 1 - ncov // 2, 0, ss * ss - 1)[..., None], 2)[..., 0]
    role, col = color_fixes(role, cov, col, pos, nrm, plain, partd)
    if A.get("dump"):
        np.savez_compressed(A["dump"], plain=plain, col=col, role=role, cov=cov, pos=pos, nrm=nrm, partd=partd)
    texdir = A["texdir"]; os.makedirs(texdir, exist_ok=True)
    t3, cov3 = t2_colors(col, role, cov, pos, nrm)
    t3f, _ = L.dilate_fill(t3, cov3, steps=6)
    p3 = os.path.join(texdir, NAME + ".png"); L.save_png(p3, t3f)
    R["texture"] = {"file": os.path.basename(p3), "size": [W, H]}
    if STAGEDIR:
        pc = np.array([[0.15, 0.35, 0.9], [0.1, 0.9, 0.9], [0.2, 0.2, 0.2], [1, 0.2, 0.2], [0.5, 0.3, 0.1], [0.05, 0.05, 0.05], [0.4, 0.4, 0.4], [0.9, 0.9, 0.2], [0.9, 0.5, 0.9], [0.2, 0.8, 0.2]], dtype=np.float32)
        rm = np.zeros((H, W, 3), dtype=np.float32); rm[cov] = pc[role[cov]]
        L.save_png(os.path.join(STAGEDIR, NAME + "_1_roles.png"), rm)
        pf, _ = L.dilate_fill(plain, cov, steps=6); L.save_png(os.path.join(STAGEDIR, NAME + "_2_baked.png"), pf)
    frole = lite_face_roles(lite, role, W, H)
    # ★材質の枠だけの直し（絵の色は変えない）：横の窓の柱の、横を向かない細い面は、つやの少ない黒い樹脂の材質にする（つやのある窓の材質では、夕日を照り返して明るい点になった）。車輪の、役割がタイヤ・金属でない小さい面は、金属
    nx = np.abs(AP.face_arrays(lite)["nrm"][:, 0]); cx = np.abs(AP.face_arrays(lite)["cen"][:, 0])
    m1 = (part == 0) & (frole == RI["Glass"]) & (nx < 0.6) & (cx > 0.55); m2 = (part >= 1) & (part < 20) & ~np.isin(frole, [RI["Wheel"], RI["Rim"]])
    frole[m1] = RI["Trim"]; frole[m2] = RI["Rim"]
    R["material_only_fix_tris"] = {"窓の柱の細い面 → 黒い樹脂": int(m1.sum()), "車輪の小さい面 → 金属": int(m2.sum())}
    R["role_tris_lite"] = set_role_materials(lite, frole)
    if STAGEDIR:
        ob.hide_render = True; lite.hide_render = False
        show_texture(p3); AP.render_views([lite], os.path.join(STAGEDIR, NAME + "_3_views.png"), VIEWS_CHECK, size=(900, 560))
    R["normals"] = {"how": "自分の形（GLB の法線は捨て、角度 36° で付け直した）"}
    R["check_lite_final"] = AP.topo_check(lite)
    objs = split_parts(lite, wheels)
    bpy.data.objects.remove(lite)
    L.export_fbx(A["fbx"], objs)
    R["fbx"] = os.path.basename(A["fbx"])
    R["seconds"] = round(time.time() - t0, 1)
    L.write_json(A["report"], R)
    L.log("終わり %.1f 秒" % R["seconds"])


if A.get("stage") == "T3":
    main()
