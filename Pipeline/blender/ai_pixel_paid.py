# -*- coding: utf-8 -*-
"""
2026-12-14 Phase 2 AIの形の試し（車1台）：有料の版（Meshy Pro）を取り込み、試し3の色の作りにして、今の車と並べる
（指示：Docs/指示_Phase2_AIの形の試し_車_有料の版を取り込んで並べる_20261214.md）。
ai_pixel_split.py を写して作った、新しい名前のスクリプト（ai_pixel_split.py・ai_pixel.py とその出力は変えない。ai_pixel.py の関数は読み込んで使う）。

  --ver A：ア（Meshy 7.5 マルチビュー 高詳細 1,759,840）を Blender で 14,000 に減らす（試し3と同じ：UV なしで Decimate、法線は元の形から写す）→ 新ア
  --ver I：イ（アを Meshy の Remesh で 14,000）をそのまま → 新イ
  --ver U：ウ（Meshy T3 Preview スマートトポロジー 13,502、前の絵）をそのまま → 新ウ（参考。色の直しはしない）

どの版も同じ作り（★試し3と同じ数字）：
  1. 取り込み：向き（前 +Y）、長さを 4.781m（今の車と同じ）、前後左右は外枠の中心、上下は いちばん低い所＝0。UV の継ぎ目で分かれた頂点をまとめ、GLB の法線は捨てて角度 36° で付け直す
  2. 確かめ（--check 1）：三角形、大きさ、絵、つながっていない面のかたまり（車輪が分かれているか）、穴・裏返り・重なり・細い三角形、車の底
  3. 展開：試し3と同じ（面の組を3回ならす → 組の境と 50° の折れで島 → 島ごとに CONFORMAL と MINIMUM_STRETCH → 外れの多い島を切る 4回 → 1m＝64ドット）
  4. 焼く：その版の元の形と色の絵 → 新しい展開、1ドットを 4×4。役割は色と位置（ai_pixel.classify。車輪の位置は版ごとに測る）
  5. 色の直し（--fix 1。新ア・新イだけ）：後ろのライトを左右とも赤、ナンバーの板を無地、ウイングを車体の青、後ろの窓をほかの窓の色
  6. 試し3の色：組ごとに 3×3 でならす → 明暗を ×0.7 → 組の明るさの 1〜99% を等しい幅の段（塗装 10・ほか 5）→ 段ごとの色み＝その段の中央値。1画素のかけらを除く
  7. 材質の枠：面ごとに、UV の中心のドットの役割。FBX へ
決まり：GLB は読むだけ。色の絵だけ使う（金属とざらつき・凹凸〔法線〕の絵は、3つの版とも使わない＝試し3と同じ）。車輪は AI の形のまま（回らない）。

使い方（PixelCityLab のフォルダから）：
  blender --background --factory-startup --python Pipeline/blender/ai_pixel_paid.py -- --stage PAID --ver A|I|U --glb <GLB> \
    --fbx <FBX> --texdir <絵のフォルダ> --name <名前> --report <JSON> --stagedir <確かめの画像のフォルダ> [--fix 1] [--check 1] [--dump <npz>]
"""
import os, sys, math, json, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
import ai_pixel as AP          # --stage PAID なので、ai_pixel の塊A・塊B は動かない（関数だけ使う）
L = AP.L
A = AP.A
R = AP.R
R["script"] = "ai_pixel_paid.py"
VER = A.get("ver", "A").upper()
NAME = A.get("name", "Sport01_AI_New" + VER)
STAGEDIR = A.get("stagedir")
FIX = A.get("fix", "0") == "1"
R.update({"ver": VER, "name": NAME, "fix": FIX})
t0 = time.time()
RI = AP.RI; ROLE_NAMES = AP.ROLE_NAMES; NB4 = AP.NB4
LENGTH = AP.LENGTH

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


# ---------------------------------------------------------------- 1. 取り込み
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


# ---------------------------------------------------------------- 2. 確かめ（形）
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


def find_wheels(co):
    """★車輪：地面に付く点（z < 1.5cm）を前後・左右の4つに分け、その中心の前後 y、左右の幅。半径は、地面に接する円（中心の高さ＝半径）に乗る点の数で決める。"""
    g = co[co[:, 2] < 0.015]
    res = []
    for sy, nm_y in ((1, "前"), (-1, "後ろ")):
        for sx, nm_x in ((-1, "左"), (1, "右")):
            m = (np.sign(g[:, 1]) == sy) & (np.sign(g[:, 0]) == sx)
            if m.sum() < 3:
                res.append(None); continue
            p = g[m]
            cy = float(np.median(p[:, 1])); x0, x1 = float(np.abs(p[:, 0]).min()), float(np.abs(p[:, 0]).max())
            side = co[(np.abs(co[:, 0]) >= x0) & (np.abs(co[:, 0]) <= x1) & (np.sign(co[:, 0]) == sx) & (np.abs(co[:, 1] - cy) < 0.6) & (co[:, 2] < 0.9)]
            best = (0, 0.0)
            for r in np.arange(0.25, 0.46, 0.0025):
                d = np.abs(np.hypot(side[:, 1] - cy, side[:, 2] - r) - r)
                n = int((d < 0.004).sum())
                if n > best[0]:
                    best = (n, float(r))
            res.append({"name": nm_x + nm_y, "y": round(cy, 4), "r": round(best[1], 4), "abs_x": [round(x0, 4), round(x1, 4)], "ground_pts": int(m.sum()), "circle_pts": best[0]})
    return res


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


def wheel_report(wheels, tri, co, lab, ev):
    """車輪ごとに：その円柱の中に、車体から離れたかたまりがあるか。無いなら、円柱の内と外をつなぐ辺の数（上＝フェンダーの側・内側＝車体の下の側）。"""
    big = np.bincount(lab).argmax()
    out = []
    for w in wheels:
        if w is None:
            out.append(None); continue
        cy, r = w["y"], w["r"]; x0, x1 = w["abs_x"]
        rr = np.hypot(co[:, 1] - cy, co[:, 2] - r); ax = np.abs(co[:, 0]); sx = 1 if w["name"].startswith("右") else -1
        side = np.sign(co[:, 0]) == sx
        # ★車輪のかたまり：頂点のすべて（98%以上）が、車輪のまわり（半径 +5cm、|x| は接地の幅の内 25cm〜外 8cm）に入る、車体でないかたまり
        near = (rr <= r + 0.05) & (ax >= x0 - 0.25) & (ax <= x1 + 0.08) & side
        labs, n = np.unique(lab[near], return_counts=True)
        sep = [int(l_) for l_, k in zip(labs, n) if l_ != big and k > 20 and near[lab == l_].mean() > 0.98]
        # 車体（いちばん大きいかたまり）の、タイヤの円柱（半径 +1cm、接地の幅 −6cm〜+4cm）の内と外をつなぐ辺
        inside = (rr <= r + 0.01) & (ax >= x0 - 0.06) & (ax <= x1 + 0.04) & side & (lab == big)
        a, b = ev[:, 0], ev[:, 1]
        cross = inside[a] != inside[b]
        o = np.where(inside[a], b, a)[cross]
        up = int((rr[o] > r + 0.01).sum()); inner = int(((rr[o] <= r + 0.01) & (ax[o] < x0 - 0.06)).sum())
        out.append({"name": w["name"], "separate_parts": len(sep), "separate_tris": [int((lab[tri[:, 0]] == s).sum()) for s in sep],
                    "verts_inside_of_body": int(inside.sum()), "tris_inside_of_body": int(inside[tri].all(1).sum()),
                    "edges_to_outside": int(cross.sum()), "edges_up_side": up, "edges_inner_side": inner})
    return out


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


# ---------------------------------------------------------------- 3. 軽い形と展開（ai_pixel_split.py の build_lite と同じ。--ver I・U は減らさない）
def build_lite(ob):
    lite = ob.copy(); lite.data = ob.data.copy(); lite.name = "AI_Pix"; lite.data.name = "AI_Pix"
    bpy.context.scene.collection.objects.link(lite)
    while lite.data.uv_layers:
        lite.data.uv_layers.remove(lite.data.uv_layers[0])
    lite.data.materials.clear()
    if VER == "A":
        TRIS = AP.TRIS
        src_tris = len(lite.data.polygons); ratio = TRIS / src_tris
        t1 = time.time()
        for attempt in range(5):
            tmp = lite.copy(); tmp.data = lite.data.copy(); bpy.context.scene.collection.objects.link(tmp)
            md = tmp.modifiers.new("dec", 'DECIMATE'); md.decimate_type = 'COLLAPSE'; md.ratio = ratio; md.use_collapse_triangulate = True
            L.apply_modifiers(tmp)
            n = len(tmp.data.polygons)
            if abs(n - TRIS) <= TRIS * 0.01 or attempt == 4:
                old = lite.data; lite.data = tmp.data; bpy.data.objects.remove(tmp); bpy.data.meshes.remove(old)
                break
            bpy.data.objects.remove(tmp)
            ratio *= TRIS / max(1, n)
        R["decimate_ratio"] = round(ratio, 6)
        R["decimate_s"] = round(time.time() - t1, 1)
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


# ---------------------------------------------------------------- 4. 焼く（ai_pixel_split.py と同じ）
def bake(ob, base, lite, W, H):
    SS = AP.SS
    t1 = time.time()
    W4, H4 = W * SS, H * SS
    base.colorspace_settings.name = 'Non-Color'
    m0 = ob.data.materials[0]; nt = m0.node_tree; nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial"); tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = base; tex.interpolation = 'Linear'
    em = nt.nodes.new("ShaderNodeEmission"); nt.links.new(tex.outputs[0], em.inputs[0]); nt.links.new(em.outputs[0], out.inputs[0])
    for p in ob.data.polygons:
        p.material_index = 0
    img_col = L.new_image("col4", W4, H4)
    mb = lite.data.materials[0]; nb_ = mb.node_tree; nb_.nodes.clear()
    o2 = nb_.nodes.new("ShaderNodeOutputMaterial"); t2 = nb_.nodes.new("ShaderNodeTexImage"); t2.image = img_col; nb_.nodes.active = t2
    e2 = nb_.nodes.new("ShaderNodeEmission"); nb_.links.new(e2.outputs[0], o2.inputs[0])
    sc = L._bake_setup(1)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True); lite.select_set(True); bpy.context.view_layer.objects.active = lite
    bpy.ops.object.bake(type='EMIT', margin=0, use_clear=False, use_selected_to_active=True, cage_extrusion=0.03, max_ray_distance=0.10)
    sc.render.bake.use_selected_to_active = False
    ob.hide_render = True
    col4 = L.image_array(img_col)
    cov4 = col4[..., 3] > 0.5
    img_pos = L.new_image("pos4", W4, H4); L.bake_pass([lite], img_pos, "POS", hide=[ob])
    pos4 = L.image_array(img_pos)[..., :3]
    img_nrm = L.new_image("nrm", W, H); L.bake_pass([lite], img_nrm, "NRM", hide=[ob])
    _n = L.image_array(img_nrm); nrm, _ = L.dilate_fill(_n[..., :3], _n[..., 3] > 0.5, steps=3)
    nrm = nrm / np.maximum(1e-6, np.linalg.norm(nrm, axis=2, keepdims=True))
    ob.hide_render = False
    R["bake_s"] = round(time.time() - t1, 1)
    L.log("焼いた：%.1f 秒（%d×%d）" % (R["bake_s"], W4, H4))
    return col4[..., :3], cov4, pos4, nrm


def roles_and_colors(rgb4, cov4, pos4, W, H):
    """役割（ai_pixel.py と同じ）と、色 col＝多い役割の点だけの平均（試し2・試し3と同じ）。"""
    SS = AP.SS
    role4 = AP.classify(rgb4, pos4, None)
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


# ---------------------------------------------------------------- 5. 色の直し（新ア・新イ）
def box(pos, b):
    """b：{"x": (lo, hi), "y": …, "z": …}。x は |x|（左右とも）か、"sx" で片側。"""
    m = np.ones(pos.shape[:2], dtype=bool)
    ax = np.abs(pos[..., 0]) if b.get("absx", True) else pos[..., 0]
    for k, arr in (("x", ax), ("y", pos[..., 1]), ("z", pos[..., 2])):
        if k in b:
            m &= (arr >= b[k][0]) & (arr <= b[k][1])
    return m


def rel_luma(col, m, strength):
    """m の中の明るさの、中央値に対する比（strength 乗。1 ならそのまま、0 なら平ら）。"""
    lum = np.maximum(AP.luma(col), 1e-4)
    med = float(np.median(lum[m])) if m.any() else 1.0
    return np.clip((lum / med) ** strength, 0.6, 1.5)


def color_fixes(role, cov, col, pos, nrm, plain):
    """★FIXP の箱（位置と向き。焼いた位置と色で測って決めた）で直す。直したドットの数と、使った色を report に残す。"""
    from mathutils.kdtree import KDTree
    P = FIXP
    rec = {}
    fixed = []   # (mask, 固定の色, 名前)：試し3の段に入れず、1色で塗る物
    h_, s_, v_ = AP.hsv(plain)
    bluep = (plain[..., 2] > plain[..., 0] * 1.5) & (s_ > 0.3)
    rear = nrm[..., 1] < -0.3
    if "rear_window" in P:
        # 後ろの窓：色の絵の色を、横の窓と比べる（同じ暗さなら、変えない）
        rw = cov & box(pos, P["rear_window"]) & (role == RI["Glass"])
        side_glass = cov & (role == RI["Glass"]) & ~rw & (np.abs(nrm[..., 0]) > 0.6)
        lr, ls = float(np.median(AP.luma(plain[rw]))), float(np.median(AP.luma(plain[side_glass])))
        rec["rear_window"] = {"px": int(rw.sum()), "rear_median": hexc(np.median(plain[rw], 0)), "side_median": hexc(np.median(plain[side_glass], 0)),
                              "rear_luma": round(lr, 3), "side_luma": round(ls, 3), "changed": False}
        if lr > ls * 1.5:
            g_med = np.median(col[side_glass], axis=0)
            col = np.where(rw[..., None], g_med[None, None, :] * rel_luma(col, rw, 0.5)[..., None], col)
            rec["rear_window"]["changed"] = True
    if "wing" in P:
        # ウイング：箱の中の、青でないドット（下の面・後ろの縁・支え）を、役割 Paint、色＝上を向く塗装の色の中央値 × その所の明るさの比（0.5乗）
        wg = cov & box(pos, P["wing"]) & ~bluep
        paint_top = cov & (role == RI["Paint"]) & ~wg & (nrm[..., 2] > 0.7)
        p_med = np.median(col[paint_top], axis=0)
        rec["wing"] = {"px": int(wg.sum()), "before": hexc(np.median(plain[wg], 0)) if wg.any() else None, "color": hexc(p_med),
                       "from": "上を向く塗装のドットの色の中央値（明るさの比を 0.5乗で残す）"}
        col = np.where(wg[..., None], p_med[None, None, :] * rel_luma(col, wg, 0.5)[..., None], col)
        role = np.where(wg, RI["Paint"], role)
    if "lamp" in P:
        # 後ろのライト：左のレンズ＝箱の中の橙（R > G×1.25、G > B×1.2）。右のレンズ＝左のレンズを左右に写した位置から 1.5cm 以内の、箱の中の青でないドット。
        # 両方を、4面の絵の後ろの図の赤 × それぞれの明るさの比（0.5乗）、役割 Light。レンズのまわりの銀の縁は、そのまま
        lb = cov & box(pos, P["lamp"]) & ~bluep
        r_, g_, b_ = plain[..., 0], plain[..., 1], plain[..., 2]
        left = lb & (pos[..., 0] < 0) & (r_ > g_ * 1.25) & (g_ > b_ * 1.2)
        lp = pos[left]
        kd = KDTree(len(lp))
        for i, p in enumerate(lp):
            kd.insert((-p[0], p[1], p[2]), i)
        kd.balance()
        cand = lb & (pos[..., 0] > 0)
        right = np.zeros_like(cand)
        for (yy, xx) in zip(*np.where(cand)):
            _co, _i, d = kd.find(tuple(pos[yy, xx]))
            if d is not None and d < 0.02:
                right[yy, xx] = True
        # 穴埋め（2回）：箱の中で、上下左右の4つのうち3つ以上がレンズのドットは、レンズに入れる
        def holes(m, region):
            for _ in range(2):
                n = sum(np.roll(m, s, a).astype(np.int32) for (s, a) in NB4)
                m = m | (region & (n >= 3))
            return m
        left = holes(left, lb & (pos[..., 0] < 0)); right = holes(right, cand)
        red = np.array(P["lamp_red"], dtype=np.float32) / 255.0
        for m in (left, right):
            col = np.where(m[..., None], red[None, None, :] * rel_luma(col, m, 0.5)[..., None], col)
        role = np.where(left | right, RI["Light"], role)
        rec["lamp"] = {"left_px": int(left.sum()), "right_px": int(right.sum()), "left_before": hexc(np.median(plain[left], 0)) if left.any() else None,
                       "right_before": hexc(np.median(plain[right], 0)) if right.any() else None, "color": hexc(red),
                       "from": "4面の絵の後ろの図の赤い画素の中央値（明るさの比を 0.5乗で残す）"}
    if "plate" in P:
        # ナンバーの板：1色（板のドットのうち、明るさが板の中央値以上のドットの色の中央値＝字のような暗い所を除く）。役割 Bumper（つやの少ない材質）
        pl = cov & rear & box(pos, P["plate"])
        lum = AP.luma(plain)
        thr = np.percentile(lum[pl], 50)
        pc = np.median(plain[pl & (lum >= thr)], axis=0)
        fixed.append((pl, pc, "ナンバーの板"))
        role = np.where(pl, RI["Bumper"], role)
        dark = pl & (lum < float(np.median(lum[pl])) * 0.8)
        rec["plate"] = {"px": int(pl.sum()), "dark_marks_px": int(dark.sum()), "color": hexc(pc)}
    if "emblem" in P:
        # 印（トランクのエンブレムのような模様）：箱の中の、まわりの塗装の明るさの中央値から ±emblem_dev を超えて外れるドットを、まわりの塗装の色で埋める
        eb = cov & box(pos, P["emblem"]) & rear
        ring = cov & box(pos, P["emblem_ring"]) & rear & ~eb & (role == RI["Paint"])
        lum = AP.luma(col)
        ref = float(np.median(lum[ring]))
        mk = eb & ((np.abs(lum - ref) > P["emblem_dev"] * ref) | (role != RI["Paint"]))
        f, _ = L.dilate_fill(col, ring | (cov & (role == RI["Paint"]) & ~mk), steps=12)
        col = np.where(mk[..., None], f, col)
        role = np.where(mk, RI["Paint"], role)
        p = pos[mk]
        rec["emblem"] = {"px": int(mk.sum()), "where": {"x": [round(float(p[:, 0].min()), 3), round(float(p[:, 0].max()), 3)], "z": [round(float(p[:, 2].min()), 3), round(float(p[:, 2].max()), 3)]} if mk.any() else None}
    R["fixes"] = rec
    L.log("色の直し：", rec)
    return role, col, fixed


def hexc(c):
    return "#%02X%02X%02X" % tuple(int(round(float(x) * 255)) for x in np.clip(c, 0, 1))


# ---------------------------------------------------------------- 6. 試し3の色（ai_pixel_split.py の t2_colors と同じ。fixed は1色で塗る）
def t2_colors(col, role, cov, fixed=()):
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
        cb = AP.masked_blur(col, m, g["blur"])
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


def normals_from_orig(lite, ob):
    """試し3と同じ：法線を元の形から写す（面と逆を向く角は、自分の法線）。"""
    def corner_normals(m_):
        a_ = np.zeros(len(m_.loops) * 3); m_.corner_normals.foreach_get("vector", a_); return a_.reshape(-1, 3)
    me = lite.data
    own = corner_normals(me)
    md = lite.modifiers.new("nt", 'DATA_TRANSFER'); md.object = ob
    md.use_loop_data = True; md.data_types_loops = {'CUSTOM_NORMAL'}; md.loop_mapping = 'POLYINTERP_NEAREST'
    L.apply_modifiers(lite)
    me = lite.data
    got = corner_normals(me)
    pn = np.zeros(len(me.polygons) * 3); me.polygons.foreach_get("normal", pn); pn = np.repeat(pn.reshape(-1, 3), 3, axis=0)
    badl = (got * pn).sum(1) < 0.2
    fixed = np.where(badl[:, None], own, got)
    me.normals_split_custom_set([tuple(v) for v in fixed])
    me.update()
    R["normals"] = {"how": "元の形から写した（DATA_TRANSFER、POLYINTERP_NEAREST）", "kept_own_corners": int(badl.sum()), "corners": int(len(badl))}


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
    (35, 20, 7.5, (0, 0, 0.6), 50),          # 斜め前（右の側面）
    (215, 20, 7.5, (0, 0, 0.6), 50),         # 斜め後ろ（左の側面）
    (180, 6, 3.2, (0, -2.0, 0.75), 50),      # 後ろの近く（尾灯・ナンバーの板・ウイング）
    (-90, 5, 7.5, (0, 0, 0.6), 50),          # 左の真横
]

# ★色の直しの箱（位置 m。x は |x|〔左右とも〕。新イの焼いた位置と色で測って決めた。新アはイと同じ位置〔イはアを Meshy で軽くした形〕）。--ver ごと
_FIX_AI = {
    "rear_window": {"x": (0.0, 0.70), "y": (-1.95, -0.90), "z": (1.00, 1.45)},
    "wing": {"x": (0.0, 0.67), "y": (-2.32, -1.95), "z": (1.085, 1.24)},          # 羽根の下の面・後ろの縁・支え（暗い灰色）。上の面は青
    "lamp": {"x": (0.38, 0.92), "y": (-2.35, -2.04), "z": (0.82, 1.03)},
    "lamp_red": (136, 54, 53),                                                       # 4面の絵の後ろの図の、赤い画素の中央値
    "plate": {"x": (0.0, 0.215), "y": (-2.40, -2.28), "z": (0.485, 0.675)},
}
# 新ウ：4つの色の直しはしない。決まり（文字・エンブレムに見える模様は消す）の、トランクの中央の印だけ（6 Lite の試し1〜3と同じ作り。まわりの塗装から 2.5% を超えて外れるドット）
_FIX_U = {
    "emblem": {"x": (0.0, 0.07), "y": (-2.50, -1.90), "z": (0.935, 0.995)},
    "emblem_ring": {"x": (0.0, 0.20), "y": (-2.50, -1.90), "z": (0.915, 1.03)},
    "emblem_dev": 0.025,
}
FIXP_ALL = {"A": _FIX_AI, "I": _FIX_AI, "U": _FIX_U}
FIXP = None


# ======================================================================== 本体
def main():
    global FIXP
    ob, base, imgs = import_glb()
    R["orig_tris"] = len(ob.data.polygons)
    _, co = tri_arrays(ob)
    wheels = find_wheels(co)
    R["wheels"] = wheels
    ok = [w for w in wheels if w]
    # 役割の車輪の円柱（ai_pixel.classify が使う）を、この版の測った値にする
    AP.WHEELS = [(float(np.mean([w["y"] for w in ok if w["name"].endswith(e)])), float(np.mean([w["r"] for w in ok if w["name"].endswith(e)]))) for e in ("前", "後ろ")]
    AP.WHEEL_R = float(np.mean([w["r"] for w in ok]))
    AP.WHEEL_X = (round(min(w["abs_x"][0] for w in ok) - 0.08, 3), round(max(w["abs_x"][1] for w in ok) + 0.08, 3))
    R["classify_wheels"] = {"WHEELS": [[round(a, 3), round(b, 3)] for a, b in AP.WHEELS], "WHEEL_R": round(AP.WHEEL_R, 3), "WHEEL_X": list(AP.WHEEL_X)}
    for k in ("belt_z", "front_lamp_y", "rear_lamp_y"):
        if k in A:
            AP.CL[k] = float(A[k])
    R["classify_CL"] = dict(AP.CL)
    L.log("車輪：", wheels, R["classify_wheels"])
    if A.get("check", "1") == "1":
        chk, bvh, tri, co2, lab, ev = checks(ob)
        chk["wheels"] = wheel_report(wheels, tri, co2, lab, ev)
        chk["bottom"] = bottom_report(bvh, wheels)
        R["check_orig"] = chk
        L.log("確かめ：", {k: v for k, v in chk.items() if k not in ("components_list",)})
        del bvh
    if STAGEDIR:
        os.makedirs(STAGEDIR, exist_ok=True)
        show_base(ob, base)
        AP.render_views([ob], os.path.join(STAGEDIR, NAME + "_0_glb_views.png"), VIEWS_CHECK)
    lite, W, H = build_lite(ob)
    rgb4, cov4, pos4, nrm = bake(ob, base, lite, W, H)
    role, cov, plain, col, pos = roles_and_colors(rgb4, cov4, pos4, W, H)
    if A.get("dump"):
        np.savez_compressed(A["dump"], plain=plain, col=col, role=role, cov=cov, pos=pos, nrm=nrm)
    fixed = []
    if FIX:
        FIXP = FIXP_ALL[VER]
        R["fix_boxes"] = FIXP
        role, col, fixed = color_fixes(role, cov, col, pos, nrm, plain)
    texdir = A["texdir"]; os.makedirs(texdir, exist_ok=True)
    t3, cov3 = t2_colors(col, role, cov, fixed)
    t3f, _ = L.dilate_fill(t3, cov3, steps=6)
    p3 = os.path.join(texdir, NAME + ".png"); L.save_png(p3, t3f)
    R["texture"] = {"file": os.path.basename(p3), "size": [W, H]}
    if STAGEDIR:
        pc = np.array([[0.15, 0.35, 0.9], [0.1, 0.9, 0.9], [0.2, 0.2, 0.2], [1, 0.2, 0.2], [0.5, 0.3, 0.1], [0.05, 0.05, 0.05], [0.4, 0.4, 0.4], [0.9, 0.9, 0.2], [0.9, 0.5, 0.9], [0.2, 0.8, 0.2]], dtype=np.float32)
        rm = np.zeros((H, W, 3), dtype=np.float32); rm[cov] = pc[role[cov]]
        L.save_png(os.path.join(STAGEDIR, NAME + "_1_roles.png"), rm)
        pf, _ = L.dilate_fill(plain, cov, steps=6)
        L.save_png(os.path.join(STAGEDIR, NAME + "_2_baked.png"), pf)
    frole = lite_face_roles(lite, role, W, H)
    R["role_tris_lite"] = set_role_materials(lite, frole)
    if STAGEDIR:
        ob.hide_render = True; lite.hide_render = False
        show_texture(p3)
        AP.render_views([lite], os.path.join(STAGEDIR, NAME + "_3_views.png"), VIEWS_CHECK)
        # 役割の色分け
        for i, m in enumerate(lite.data.materials):
            m.node_tree.nodes.clear()
            o4 = m.node_tree.nodes.new("ShaderNodeOutputMaterial"); bs = m.node_tree.nodes.new("ShaderNodeBsdfDiffuse"); bs.inputs[0].default_value = (*pc[i], 1)
            m.node_tree.links.new(bs.outputs[0], o4.inputs[0])
            m.diffuse_color = (*pc[i], 1)
        AP.render_views([lite], os.path.join(STAGEDIR, NAME + "_4_role_views.png"), VIEWS_CHECK)
    if VER == "A":
        normals_from_orig(lite, ob)
    else:
        R["normals"] = {"how": "この版の形のまま（GLB の法線は捨て、角度 36° で付け直した）"}
    R["check_lite_final"] = AP.topo_check(lite)
    L.export_fbx(A["fbx"], [lite])
    R["fbx"] = os.path.basename(A["fbx"])
    R["seconds"] = round(time.time() - t0, 1)
    L.write_json(A["report"], R)
    L.log("終わり %.1f 秒" % R["seconds"])


main()
