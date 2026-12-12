# -*- coding: utf-8 -*-
"""
2026-12-13 Phase 2 AIの形の試し（車1台）：直しを1つずつ分けて並べる（指示：Docs/指示_Phase2_AIの形の試し_車_直しを1つずつ分けて並べる_20261212.md）。
「AIドット絵」（ai_pixel.py --stage B）は、①形を軽くする ②色をまとめる ③絵を粗くする を同時にかけていた。1つずつ分けた版を3つ作る。

  試し1（Sport01_AI_T1）：形は元のまま（128,442）。絵を 1m＝64ドットに粗くするだけ（焼いた色をそのまま。文字のような模様だけ消す）
  試し2（Sport01_AI_T2）：形は元のまま。1m＝64ドット。明暗を残して段だけ付ける（塗装 10色、ほかの組 5色。色みは段ごと）
  試し3（Sport01_AI_T3）：軽い形（14,000。前回の AIドット絵と同じ形と展開）。色は試し2と同じ絵

作り方（★はこのスクリプトで決めた数字。report に残す）：
  1. 前回の「軽い形」と「展開」（島 1,635、1024×720）を、ai_pixel.py と同じ手順で作り直す（ai_pixel.py の関数を読み込んで使う。ai_pixel.py とその出力は変えない）
  2. 元の色を軽い形の展開へ焼く（1ドットを 4×4）。試し1の色＝4×4 の平均そのまま。試し2の色＝役割ごとの点の平均（前回と同じ）から段を付ける
  3. 元の形の展開：元の三角形ごとに、いちばん合う軽い形の三角形（近くて向きがそろう物）を選び、その三角形の UV の写し方（平面へ写して、同じ比で広げる）で
     元の三角形の3つの角の UV を決める。→ 元の形でも、軽い形と同じ絵（同じ並び）がそのまま使える
  4. 法線：元の形は角度 36°（AI色そのままと同じ）。軽い形は元の形から写す（前回と同じ）

使い方（PixelCityLab のフォルダから）：
  blender --background --factory-startup --python Pipeline/blender/ai_pixel_split.py -- --stage SPLIT --glb <GLB> \
    --fbxdir <FBX のフォルダ> --texdir <絵のフォルダ> --report <JSON> --stagedir <確かめの画像のフォルダ> --name Sport01_AI_T [--dump <npz。模様の場所を調べるための配列>]
決まり：GLB は読むだけ。つやの絵・凹凸の絵は使わない（色の絵だけ）。車輪は AI の形のまま（回らない）。
"""
import os, sys, math, json, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import ai_pixel as AP          # --stage SPLIT なので、ai_pixel の塊A・塊B は動かない（関数だけ使う）
L = AP.L
A = AP.A
R = AP.R
R["script"] = "ai_pixel_split.py"
BASE = A.get("name", "Sport01_AI_T")
NAMES = {1: BASE + "1", 2: BASE + "2", 3: BASE + "3"}
STAGEDIR = A.get("stagedir")
t0 = time.time()
RI = AP.RI; ROLE_NAMES = AP.ROLE_NAMES; NB4 = AP.NB4

# ★試し2の色の組：明暗を弱める倍率（contrast）、段の数（k）、まとめる前にならす回数（3×3、blur）
T2G = [
    dict(name="塗装", roles=["Paint"], k=10, contrast=0.70, blur=2),
    dict(name="窓", roles=["Glass"], k=5, contrast=0.70, blur=2),
    dict(name="黒い樹脂", roles=["Trim", "Bumper", "Under"], k=5, contrast=0.70, blur=2),
    dict(name="タイヤ", roles=["Wheel"], k=5, contrast=0.70, blur=2),
    dict(name="灯り（赤）", roles=["Light"], red=True, k=5, contrast=0.70, blur=1),
    dict(name="灯り（白）", roles=["Light"], red=False, k=5, contrast=0.70, blur=1),
    dict(name="金属（ホイール・めっき）", roles=["Chrome", "Rim", "Brake"], k=5, contrast=0.70, blur=1),
]
BAND_Q = (1.0, 99.0)   # ★段の幅を決める明るさの範囲（組の中の分位。外は端の段へ）


# ---------------------------------------------------------------- 1. 軽い形と展開（ai_pixel.py の stage_b と同じ手順・同じ数字）
def build_lite(ob):
    lite = ob.copy(); lite.data = ob.data.copy(); lite.name = "AI_Pix"; lite.data.name = "AI_Pix"
    bpy.context.scene.collection.objects.link(lite)
    while lite.data.uv_layers:
        lite.data.uv_layers.remove(lite.data.uv_layers[0])
    lite.data.materials.clear()
    TRIS = AP.TRIS
    src_tris = len(lite.data.polygons); ratio = TRIS / src_tris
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
    L.triangulate(lite); L.smooth_by_angle(lite, AP.SMOOTH); lite.data.update()
    R["decimate_ratio"] = round(ratio, 6)
    R["check_lite"] = AP.topo_check(lite)
    L.log("軽い形：", R["check_lite"])
    lite.data.materials.append(L.ensure_material("Bake"))
    R["face_class_changed"] = AP.smooth_face_classes(lite, AP.CL_UV["class_smooth"])
    L.mark_seams(lite, AP.CL_UV["seam_deg"])
    R["uv_rounds"] = AP.unwrap_even(lite, AP.CL_UV["rounds"], AP.CL_UV["spread"])
    W, H, uvrec = L.layout_uv([lite], 64)
    R["uv_lite"] = {k: (round(v, 4) if isinstance(v, float) else v) for k, v in uvrec.items()}
    R["dens_lite"] = density(lite, W, H)
    L.log("軽い形の展開：%d×%d、島 %d" % (W, H, uvrec["islands"]), R["dens_lite"])
    return lite, W, H


def density(o, W, H):
    """三角形ごとの 1m あたりのドット（面積で重みを付けた分位、±10% を外れる面積の割合）。"""
    F = AP.face_arrays(o)
    ok = F["area"] > 1e-8
    dens = np.sqrt(F["uva"][ok] * W * H / F["area"][ok]); w8 = F["area"][ok]
    o_ = np.argsort(dens); c_ = np.cumsum(w8[o_]); c_ /= c_[-1]
    q = lambda p: round(float(dens[o_][min(len(o_) - 1, np.searchsorted(c_, p))]), 1)
    return {"min": round(float(dens.min()), 1), "p05": q(0.05), "median": q(0.5), "p95": q(0.95), "max": round(float(dens.max()), 1),
            "outside_10pct_area_pct": round(float(w8[np.abs(dens - 64) > 6.4].sum() / w8.sum() * 100), 2),
            "zero_area_tris": int((~ok).sum())}


# ---------------------------------------------------------------- 2. 焼く（ai_pixel.py の stage_b と同じ）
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
    """役割（ai_pixel.py の stage_b と同じ）と、2つの色：plain＝4×4 の点の平均そのまま（試し1）、col＝多い役割の点だけの平均（試し2）。"""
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
    # 役割の 1画素のかけら・境のならし（ai_pixel.py と同じ）。役割は材質の枠と色の組に使う（試し1の色は変えない）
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


# ---------------------------------------------------------------- 文字のような模様を消す（尾灯の中の曲線、トランクの丸い印）
def dilate(m, r):
    o = m.copy()
    for _ in range(r):
        o = o | np.roll(o, 1, 0) | np.roll(o, -1, 0) | np.roll(o, 1, 1) | np.roll(o, -1, 1)
    return o


def erode(m, r):
    o = m.copy()
    for _ in range(r):
        o = o & np.roll(o, 1, 0) & np.roll(o, -1, 0) & np.roll(o, 1, 1) & np.roll(o, -1, 1)
    return o


def find_marks(role, cov, col, pos, nrm, img):
    """★模様の場所（絵の上のドット。img＝試し1の色〔4×4 の平均〕で調べた）。
    尾灯の中の曲線：後ろの灯り（役割 Light、後ろ向き）の内側（上下左右も灯りのドット）で、同じ側・同じ高さ（±1ドット）の灯りの明るさの 70% 点の
      MARK["lamp_ratio"] 倍より暗いドット（灯りは上が明るく下が暗いので、高さごとに比べる）。
    トランクの丸い印：後ろの中央（|x| < MARK["trunk_x"]、高さ MARK["trunk_z"]、後ろ向き）で、まわりの塗装の明るさの中央値から MARK["trunk_dev"] を超えて外れるドット。"""
    lum = AP.luma(img)
    rear = cov & (pos[..., 1] < MARK["rear_y"]) & (nrm[..., 1] < -0.3)
    lampR = rear & (role == RI["Light"])
    inner = lampR & np.roll(lampR, 1, 0) & np.roll(lampR, -1, 0) & np.roll(lampR, 1, 1) & np.roll(lampR, -1, 1)
    ref = np.zeros_like(lum)
    side = np.sign(pos[..., 0]); zb = np.round(pos[..., 2] * 64).astype(np.int32)
    for sd in (-1, 1):
        for b in np.unique(zb[lampR & (side == sd)]):
            m = lampR & (side == sd) & (np.abs(zb - b) <= 1)
            ref[lampR & (side == sd) & (zb == b)] = np.percentile(lum[m], 70)
    lamp_mark = inner & (lum < MARK["lamp_ratio"] * ref)
    x, z = pos[..., 0], pos[..., 2]
    box = rear & (np.abs(x) < MARK["trunk_x"]) & (z > MARK["trunk_z"][0]) & (z < MARK["trunk_z"][1])
    paint_ring = rear & (role == RI["Paint"]) & (np.abs(x) < 0.2) & (z > MARK["trunk_z"][0] - 0.03) & (z < MARK["trunk_z"][1] + 0.06) & ~box
    trunk_mark = np.zeros_like(box)
    if paint_ring.any() and box.any():
        ref = float(np.median(lum[paint_ring]))
        trunk_mark = box & ((np.abs(lum - ref) > MARK["trunk_dev"] * ref) | (role != RI["Paint"]))
    R["marks"] = {"lamp_red_px": int(lampR.sum()), "lamp_mark_px": int(lamp_mark.sum()), "trunk_box_px": int(box.sum()), "trunk_mark_px": int(trunk_mark.sum())}
    if lamp_mark.any():
        p = pos[lamp_mark]; R["marks"]["lamp_mark_where"] = {"x": [round(float(p[:, 0].min()), 3), round(float(p[:, 0].max()), 3)], "z": [round(float(p[:, 2].min()), 3), round(float(p[:, 2].max()), 3)]}
    if trunk_mark.any():
        p = pos[trunk_mark]; R["marks"]["trunk_mark_where"] = {"x": [round(float(p[:, 0].min()), 3), round(float(p[:, 0].max()), 3)], "z": [round(float(p[:, 2].min()), 3), round(float(p[:, 2].max()), 3)]}
    L.log("模様：", R["marks"])
    return lamp_mark, trunk_mark, lampR


def fill_from(img, mask, src, steps=12):
    """mask のドットを、src（となりの、同じ役割のドット）の色で、外から順に埋める。"""
    f, _ = L.dilate_fill(img, src & ~mask, steps=steps)
    return np.where(mask[..., None], f, img)


MARK = {"rear_y": -1.90, "lamp_ratio": 0.88, "trunk_x": 0.06, "trunk_z": (0.89, 0.96), "trunk_dev": 0.015}


# ---------------------------------------------------------------- 試し2の色：明暗を残して、段だけ付ける
def t2_colors(col, role, cov, lampR_all):
    H, W = role.shape
    h_, s_, v_ = AP.hsv(col)
    redish = ((h_ < 30) | (h_ > 330)) & (s_ > 0.35)
    grp = np.full((H, W), -1, dtype=np.int32)
    for gi, g in enumerate(T2G):
        m = cov & np.isin(role, [RI[n_] for n_ in g["roles"]])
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
            ch = np.median(chroma_all[mj], axis=0)          # 色み：段ごとの中央値（明るい段と暗い段で、色みが少し動く）
            c = np.clip(ch * (lo + (j + 0.5) * step), 0, 1)
            lab[mj] = len(pal); pal.append(c); used.append(j)
        R["t2_groups"].append({"name": g["name"], "px": int(m.sum()), "Lref": round(Lref, 3), "contrast": g["contrast"], "blur": g["blur"],
                               "band_lo_hi": [round(float(lo), 3), round(float(hi), 3)], "step": round(float(step), 4), "colors": len(used),
                               "palette": ["#%02X%02X%02X" % tuple(int(round(x * 255)) for x in pal[i]) for i in range(start, len(pal))]})
    pal = np.array(pal, dtype=np.float32)
    lab, n_iso = AP.clean_isolated(lab, grp, H, W)
    R["t2_isolated_px"] = n_iso
    res = np.zeros((H, W, 3), dtype=np.float32)
    covf = lab >= 0
    res[covf] = pal[lab[covf]]
    R["t2_colors_used"] = {g["name"]: int(len(np.unique(lab[(grp == gi) & covf]))) for gi, g in enumerate(T2G) if ((grp == gi) & covf).any()}
    R["t2_colors_total"] = int(len(np.unique(lab[covf])))
    L.log("試し2 色の数：", R["t2_colors_used"], "合わせて", R["t2_colors_total"], "、1画素のかけら", n_iso)
    return res, covf


def count_colors(img, cov, role):
    """試し1：役割ごとの色の数（8bit にした値で数える）。"""
    q = np.round(np.clip(img, 0, 1) * 255).astype(np.int32)
    key = (q[..., 0] << 16) | (q[..., 1] << 8) | q[..., 2]
    out = {}
    for n_ in ROLE_NAMES:
        m = cov & (role == RI[n_])
        if m.any():
            out[n_] = int(len(np.unique(key[m])))
    out["合わせて"] = int(len(np.unique(key[cov])))
    return out


# ---------------------------------------------------------------- 3. 元の形の展開（軽い形の展開を写す）
def transfer_uv(orig, lite, W, H, cov, role, frole_lite):
    ml = lite.data; nl = len(ml.polygons)
    tl = np.zeros(nl * 3, dtype=np.int64); ml.polygons.foreach_get("vertices", tl); tl = tl.reshape(nl, 3)
    cl = np.zeros(len(ml.vertices) * 3); ml.vertices.foreach_get("co", cl); cl = cl.reshape(-1, 3)
    ul = np.zeros(len(ml.loops) * 2); ml.uv_layers.active.data.foreach_get("uv", ul); ul = ul.reshape(nl, 3, 2)
    nml = np.zeros(nl * 3); ml.polygons.foreach_get("normal", nml); nml = nml.reshape(nl, 3)
    bvh = BVHTree.FromPolygons([tuple(v) for v in cl], [tuple(t) for t in tl], all_triangles=True)
    mo = orig.data; no = len(mo.polygons)
    to = np.zeros(no * 3, dtype=np.int64); mo.polygons.foreach_get("vertices", to); to = to.reshape(no, 3)
    co = np.zeros(len(mo.vertices) * 3); mo.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    nmo = np.zeros(no * 3); mo.polygons.foreach_get("normal", nmo); nmo = nmo.reshape(no, 3)
    cen = co[to].mean(1)
    pick = np.zeros(no, dtype=np.int64); how = np.zeros(no, dtype=np.int32); dd = np.zeros(no)
    for i in range(no):
        c = Vector(cen[i]); n = nmo[i]
        best = -1; bd = 1e9; bdot = -2.0; bany = -1
        for (_loc, _nor, idx, d) in bvh.find_nearest_range(c, UVT["range"]):
            dt = float(nml[idx] @ n)
            if dt >= UVT["min_dot"]:
                if d < bd:
                    bd = d; best = idx
            elif dt > bdot:
                bdot = dt; bany = idx
        if best >= 0:
            pick[i] = best; how[i] = 0; dd[i] = bd
        elif bany >= 0:
            pick[i] = bany; how[i] = 1
        else:
            _loc, _nor, idx, d = bvh.find_nearest(c)
            pick[i] = idx; how[i] = 2; dd[i] = d
    A_ = cl[tl[pick, 0]]; B_ = cl[tl[pick, 1]]; C_ = cl[tl[pick, 2]]
    e1 = B_ - A_; e2 = C_ - A_
    g11 = (e1 * e1).sum(1); g12 = (e1 * e2).sum(1); g22 = (e2 * e2).sum(1); det = np.maximum(g11 * g22 - g12 ** 2, 1e-18)
    uA = ul[pick, 0]; uB = ul[pick, 1]; uC = ul[pick, 2]
    U = np.zeros((no, 3, 2)); bmin = np.zeros((no, 3))
    for k in range(3):
        d = co[to[:, k]] - A_
        r1 = (d * e1).sum(1); r2 = (d * e2).sum(1)
        s = (g22 * r1 - g12 * r2) / det; t = (g11 * r2 - g12 * r1) / det
        U[:, k] = uA + s[:, None] * (uB - uA) + t[:, None] * (uC - uA)
        bmin[:, k] = np.minimum(np.minimum(s, t), 1 - s - t)
    # 元の形の UV を入れ替える（AI の UV は焼いたあとなので捨てる）
    while mo.uv_layers:
        mo.uv_layers.remove(mo.uv_layers[0])
    mo.uv_layers.new(name="UVMap")
    mo.uv_layers.active.data.foreach_set("uv", U.reshape(-1))
    mo.update()
    # 点検：裏返り（軽い形の三角形と UV の向きが逆）、島の外（埋めた色の所）に掛かる角、1m あたりのドット
    def sgn(u):
        return np.sign((u[:, 1, 0] - u[:, 0, 0]) * (u[:, 2, 1] - u[:, 0, 1]) - (u[:, 2, 0] - u[:, 0, 0]) * (u[:, 1, 1] - u[:, 0, 1]))
    flipped = int((sgn(U) * sgn(ul[pick]) < 0).sum())
    F = AP.face_arrays(orig)
    px = np.clip((U[..., 0] * W).astype(int), 0, W - 1); py = np.clip((U[..., 1] * H).astype(int), 0, H - 1)
    off = ~cov[py, px]                    # 角が、島の外（焼いていない所。となりの色で埋めた）に入る
    off_tri = off.any(1)
    area = F["area"]
    R["uv_orig"] = {"how": "元の三角形ごとに、近くて向きのそろう軽い形の三角形（%.0fcm 以内・向きの内積 %.1f 以上で いちばん近い物）の UV の写し方で、3つの角の UV を決めた" % (UVT["range"] * 100, UVT["min_dot"]),
                    "picked_same_dir": int((how == 0).sum()), "picked_best_dot": int((how == 1).sum()), "picked_nearest": int((how == 2).sum()),
                    "dist_p95_mm": round(float(np.percentile(dd[how == 0], 95) * 1000), 2) if (how == 0).any() else None,
                    "flipped_tris": flipped, "corner_outside_tri_p99_bary": round(float(np.percentile(-np.minimum(bmin.min(1), 0), 99)), 3),
                    "tris_touching_fill_pct_area": round(float(area[off_tri].sum() / area.sum() * 100), 2)}
    R["dens_orig"] = density(orig, W, H)
    L.log("元の形の展開：", R["uv_orig"], R["dens_orig"])
    # 材質の枠：面ごとに、UV の中心のドットの役割（島の外なら、選んだ軽い形の三角形の役割）
    uvc = U.mean(1)
    fx = np.clip((uvc[:, 0] * W).astype(int), 0, W - 1); fy = np.clip((uvc[:, 1] * H).astype(int), 0, H - 1)
    fr = role[fy, fx]
    fr = np.where(fr < 0, frole_lite[pick], fr)
    return fr


UVT = {"range": 0.03, "min_dot": 0.5}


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
    """前回と同じ：法線を元の形から写す（面と逆を向く角は、自分の法線）。"""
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
    R["normals_t3"] = {"how": "元の形から写した（DATA_TRANSFER、POLYINTERP_NEAREST）", "kept_own_corners": int(badl.sum()), "corners": int(len(badl))}


def show_texture(path):
    """確かめの画像用：役割の材質すべてに、この絵（Closest）を貼る。"""
    name = os.path.basename(path)
    img = bpy.data.images.get(name) or bpy.data.images.load(path)
    img.reload()
    for n_ in ROLE_NAMES:
        m = L.ensure_material(n_)
        nt = m.node_tree; nt.nodes.clear()
        o3 = nt.nodes.new("ShaderNodeOutputMaterial"); t3 = nt.nodes.new("ShaderNodeTexImage"); t3.image = img; t3.interpolation = 'Closest'
        bs = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(t3.outputs[0], bs.inputs[0]); nt.links.new(bs.outputs[0], o3.inputs[0]); nt.nodes.active = t3


VIEWS_CHECK = [
    (35, 20, 7.5, (0, 0, 0.6), 50),          # 斜め前（右の側面）
    (-35, 20, 7.5, (0, 0, 0.6), 50),         # 斜め前（左の側面）
    (180, 6, 2.6, (0, -2.2, 0.8), 50),       # 後ろの近く（尾灯・トランクの印）
    (0, 8, 4.2, (0, 0, 0.55), 50),           # 正面
]


# ======================================================================== 本体
def main():
    ob, base = AP.import_glb()
    R["orig_tris"] = len(ob.data.polygons)
    lite, W, H = build_lite(ob)
    rgb4, cov4, pos4, nrm = bake(ob, base, lite, W, H)
    role, cov, plain, col, pos = roles_and_colors(rgb4, cov4, pos4, W, H)
    if A.get("dump"):
        np.savez_compressed(A["dump"], plain=plain, col=col, role=role, cov=cov, pos=pos, nrm=nrm)
    # 模様を消す（試し1・試し2の両方。役割も、まわりの役割にする）
    lamp_mark, trunk_mark, lampR = find_marks(role, cov, col, pos, nrm, plain)
    src_lamp = cov & (role == RI["Light"]) & ~lamp_mark
    src_paint = cov & (role == RI["Paint"]) & ~trunk_mark
    plain = fill_from(plain, lamp_mark, src_lamp); plain = fill_from(plain, trunk_mark, src_paint)
    col = fill_from(col, lamp_mark, src_lamp); col = fill_from(col, trunk_mark, src_paint)
    role = np.where(lamp_mark, RI["Light"], role); role = np.where(trunk_mark, RI["Paint"], role)
    R["role_px_after_marks"] = {n_: int((role == RI[n_]).sum()) for n_ in ROLE_NAMES if (role == RI[n_]).any()}
    # 試し1の絵
    texdir = A["texdir"]; os.makedirs(texdir, exist_ok=True)
    t1, _ = L.dilate_fill(plain, cov, steps=6)
    p1 = os.path.join(texdir, NAMES[1] + ".png"); L.save_png(p1, t1)
    R["t1_colors"] = count_colors(plain, cov, role)
    L.log("試し1 色の数：", R["t1_colors"])
    # 試し2・試し3の絵
    t2, cov2 = t2_colors(col, role, cov, lampR)
    t2f, _ = L.dilate_fill(t2, cov2, steps=6)
    p2 = os.path.join(texdir, NAMES[2] + ".png"); L.save_png(p2, t2f)
    p3 = os.path.join(texdir, NAMES[3] + ".png"); L.save_png(p3, t2f)
    R["textures"] = {"size": [W, H], "t1": os.path.basename(p1), "t2": os.path.basename(p2), "t3": os.path.basename(p3) + "（試し2と同じ絵）"}
    if STAGEDIR:
        os.makedirs(STAGEDIR, exist_ok=True)
        pc = np.array([[0.15, 0.35, 0.9], [0.1, 0.9, 0.9], [0.2, 0.2, 0.2], [1, 0.2, 0.2], [0.5, 0.3, 0.1], [0.05, 0.05, 0.05], [0.4, 0.4, 0.4], [0.9, 0.9, 0.2], [0.9, 0.5, 0.9], [0.2, 0.8, 0.2]], dtype=np.float32)
        rm = np.zeros((H, W, 3), dtype=np.float32); rm[cov] = pc[role[cov]]
        rm[lamp_mark] = (1, 1, 1); rm[trunk_mark] = (1, 1, 0)
        L.save_png(os.path.join(STAGEDIR, BASE + "_roles_marks.png"), rm)
    # 材質の枠（軽い形）
    frole_lite = lite_face_roles(lite, role, W, H)
    # 3. 元の形の展開（軽い形の展開を写す）
    frole_orig = transfer_uv(ob, lite, W, H, cov, role, frole_lite)
    R["role_tris_orig"] = set_role_materials(ob, frole_orig)
    R["role_tris_lite"] = set_role_materials(lite, frole_lite)
    if STAGEDIR:
        ob.hide_render = False; lite.hide_render = True
        show_texture(p1); AP.render_views([ob], os.path.join(STAGEDIR, NAMES[1] + "_views.png"), VIEWS_CHECK)
        show_texture(p2); AP.render_views([ob], os.path.join(STAGEDIR, NAMES[2] + "_views.png"), VIEWS_CHECK)
        ob.hide_render = True; lite.hide_render = False
        AP.render_views([lite], os.path.join(STAGEDIR, NAMES[3] + "_views.png"), VIEWS_CHECK)
        ob.hide_render = False
    # 4. 法線（軽い形だけ、元の形から写す）
    normals_from_orig(lite, ob)
    R["check_orig"] = AP.topo_check(ob)
    fbxdir = A["fbxdir"]
    L.export_fbx(os.path.join(fbxdir, NAMES[1] + ".fbx"), [ob])
    L.export_fbx(os.path.join(fbxdir, NAMES[2] + ".fbx"), [ob])
    L.export_fbx(os.path.join(fbxdir, NAMES[3] + ".fbx"), [lite])
    R["fbx"] = [NAMES[i] + ".fbx" for i in (1, 2, 3)]
    R["seconds"] = round(time.time() - t0, 1)
    L.write_json(A["report"], R)
    L.log("終わり %.1f 秒" % R["seconds"])


main()
