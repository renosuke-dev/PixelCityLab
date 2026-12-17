# -*- coding: utf-8 -*-
"""
2026-12-17 Phase 2 AIの形の試し（設備1つ）：スマートトポロジーの自動販売機（Meshy T3 Preview）を取り込み、車の新エと同じ作りの色にする
（指示：Docs/指示_Phase2_AIの形の試し_自動販売機を取り込んで並べる_20261217.md）。
ai_pixel_t3.py（車の新エ）の作り方を写した、新しい名前のスクリプト。ai_pixel_t3.py・ai_pixel.py とその出力は変えない（同じ所は、関数を読み込んで使う）。

  1. 取り込みと確かめ：高さを、今の自動販売機（Vending01_C3）と同じ 1.9375m に。正面は −Y（Unity の −Z。今の自動販売機と同じ）。頂点をまとめ、法線は角度 36° で付け直す
  2. 形の直し（GLB は読むだけ。取り込んだ形を直す）：
     a. 窓の中の面が2枚あり、1〜2mm の差で交差していた → 離れた1枚（2三角形）を除く
     b. 外から（124方向、1cm おきの視線）裏だけが見える面 → 裏側の面を足す
  3. 展開：車の新エと同じ（1m＝64ドット、開き直し 10回まで）。色は、1ドットを 4×4 の点で、同じ面の同じ位置から直接写す
  4. 役割：色（HSV）と、窓の中の面かどうか、どのかたまりか、で決める（GROUPS）
  5. 色の直し：ボタン・硬貨の入口・枠などの小さい部品の側面に写った、まわりの青・水色を、その部品の色にする
  6. 色：車の新エと同じ（組ごとにならす〔物の上で近い点と平均〕→ 明暗 ×0.7 → 段）。★段の幅に下限（MIN_STEP）を付けた（平らな塗装で、見分けられない差の段を作らないため）
  7. 法線：自分の形。★面の広さで重みを付ける（1m の平らな面と、幅 1〜2cm の角の面が続くので、角度だけでならすと、平らな面の全体に陰影が付く）
決まり：色の絵だけ使う（金属とざらつき・凹凸〔法線〕の絵は使わない）。

使い方（PixelCityLab のフォルダから）：
  blender --background --factory-startup --python Pipeline/blender/ai_pixel_vending.py -- --stage VEND --glb <GLB> \
    --fbx <FBX> --texdir <絵のフォルダ> --name Vending01_AI_T3 --report <JSON> --stagedir <確かめの画像のフォルダ>
"""
import os, sys, math, json, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
import ai_pixel_t3 as T3       # --stage VEND なので、車の処理は動かない（関数だけ使う）
AP = T3.AP; L = T3.L; A = T3.A; R = T3.R
R["script"] = "ai_pixel_vending.py"
NAME = A.get("name", "Vending01_AI_T3"); R["name"] = NAME
STAGEDIR = A.get("stagedir")
HEIGHT = float(A.get("height", "1.9375"))   # ★今の自動販売機 Vending01_C3 の高さ（0.484375マス × 4m）
MIN_STEP = 0.025                            # ★段の幅の下限（明るさ 0〜1）
t0 = time.time()

# ★色の組と段の数（明暗 ×0.7、ならす 2回は車の塗装と同じ。小さい物は 1回）。slot＝材質の枠
GROUPS = [
    dict(name="塗装（白）", k=5, blur=2, slot="Paint"),
    dict(name="塗装（青）", k=8, blur=2, slot="Paint"),
    dict(name="塗装（水色）", k=5, blur=2, slot="Paint"),
    dict(name="塗装（波の重なりの、うすい青）", k=5, blur=2, slot="Paint"),
    dict(name="塗装（波の重なりの、うすい水色）", k=4, blur=2, slot="Paint"),
    dict(name="黒い樹脂（枠・脚・口）", k=5, blur=2, slot="Trim"),
    dict(name="窓の中の面", k=4, blur=2, slot="Window"),
    dict(name="棚の板とふた", k=3, blur=1, slot="Window"),
    dict(name="缶・ボトル（赤）", k=4, blur=1, slot="Window"),
    dict(name="缶・ボトル（橙）", k=4, blur=1, slot="Window"),
    dict(name="缶・ボトル（緑）", k=4, blur=1, slot="Window"),
    dict(name="缶・ボトル（青）", k=4, blur=1, slot="Window"),
    dict(name="薄いボトル（茶）", k=2, blur=1, slot="Window"),
    dict(name="薄いボトル（緑）", k=2, blur=1, slot="Window"),
    dict(name="棚の暗いボタン", k=2, blur=1, slot="Window"),
    dict(name="金属（ボタン・硬貨の入口）", k=5, blur=1, slot="Metal"),
    dict(name="塗装（屋根の上の、青みの白）", k=3, blur=2, slot="Paint"),
]
CONTRAST = 0.70
WHITE, BLUE, CYAN, BLUE2, CYAN2, DARK, WALL, SHELF, RED, ORANGE, GREEN, BBLUE, GHOST1, GHOST2, SHELFBTN, METAL, WHITE2 = range(17)
PAINTS = (WHITE, BLUE, CYAN, BLUE2, CYAN2, WHITE2)
SLOTS = ["Paint", "Trim", "Window", "Metal"]


# ---------------------------------------------------------------- 1. 取り込みと確かめ
def import_glb():
    L.reset_scene()
    bpy.context.scene.view_settings.view_transform = 'Standard'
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
    co = np.array([tuple(v.co) for v in me.vertices]); mn, mx = co.min(0), co.max(0)
    R["glb_in_blender"] = {"verts": len(co), "tris": len(me.polygons), "min": mn.round(4).tolist(), "max": mx.round(4).tolist()}
    imgs = {}
    for l in me.materials[0].node_tree.links:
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
    # ★向き：正面（窓・ボタンのある面）は、この GLB では −Y のまま使う（回さない）。左右は外枠の中心、前後は本体（かたまりの1番目）の中心、上下は いちばん低い所＝0
    s = HEIGHT / (mx[2] - mn[2])
    me.transform(Matrix.Scale(s, 4))
    bm = bmesh.new(); bm.from_mesh(me); nv = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6)
    bm.to_mesh(me); bm.free()
    if me.has_custom_normals:
        with bpy.context.temp_override(object=ob, active_object=ob):
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
    L.smooth_by_angle(ob, AP.SMOOTH)
    fc, _ = components(ob)
    tri, co = T3.tri_arrays(ob); B = co[np.unique(tri[fc == 0])]
    me.transform(Matrix.Translation(Vector((-(co[:, 0].min() + co[:, 0].max()) / 2, -(B[:, 1].min() + B[:, 1].max()) / 2, -co[:, 2].min()))))
    me.update()
    tri, co = T3.tri_arrays(ob); B = co[np.unique(tri[fc == 0])]; d = co.max(0) - co.min(0); bd = B.max(0) - B.min(0)
    R["scale"] = round(s, 5); R["merged_verts"] = [nv, len(me.vertices)]
    R["dims_m"] = {"width": round(float(d[0]), 4), "depth": round(float(d[1]), 4), "height": round(float(d[2]), 4),
                   "body_width_depth_height": bd.round(4).tolist(), "body_z": [round(float(B[:, 2].min()), 4), round(float(B[:, 2].max()), 4)]}
    L.log("倍率 %.4f、大きさ" % s, R["dims_m"], "頂点 %d → %d、三角形 %d" % (nv, len(me.vertices), len(me.polygons)))
    return ob, imgs["色"]


def components(ob):
    """面ごとの、つながっていないかたまりの番号（三角形の多い順。同じ数なら、左から）。"""
    me = ob.data; tri, co = T3.tri_arrays(ob)
    ev = np.zeros(len(me.edges) * 2, dtype=np.int64); me.edges.foreach_get("vertices", ev)
    lab = T3.comp_labels(len(co), ev.reshape(-1, 2)); fl = lab[tri[:, 0]]
    roots, n = np.unique(fl, return_counts=True)
    key = sorted(range(len(roots)), key=lambda i: (-n[i], round(float(co[lab == roots[i]][:, 0].mean()), 3)))
    cid = {roots[i]: j for j, i in enumerate(key)}
    return np.array([cid[x] for x in fl], dtype=np.int64), len(roots)


def describe(ob, fc):
    """かたまりごとの、三角形・大きさ・色（中央値）・体積（閉じていて負なら、裏返り）・開いた辺。"""
    tri, co = T3.tri_arrays(ob); F = AP.face_arrays(ob); col = AP.sample(T3.BASE_RGB, F["uv"].mean(1))
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.faces.ensure_lookup_table()
    op = np.zeros(fc.max() + 1, dtype=int)
    for e in bm.edges:
        if e.is_boundary:
            op[fc[e.link_faces[0].index]] += 1
    bm.free(); out = []
    for c in range(fc.max() + 1):
        m = fc == c; q = co[np.unique(tri[m])]; P = co[tri[m]] - q.mean(0)
        vol = float((P[:, 0] * np.cross(P[:, 1], P[:, 2])).sum() / 6.0)
        out.append({"id": c, "tris": int(m.sum()), "min": q.min(0).round(3).tolist(), "max": q.max(0).round(3).tolist(), "volume_cm3": round(vol * 1e6, 1), "open_edges": int(op[c]),
                    "color": T3.hexc(np.median(col[m], 0)), "name": part_name(q.min(0), q.max(0), int(m.sum()))})
    return out


def part_name(lo, hi, n):
    """★かたまりの中身（位置と大きさで決める。この GLB だけの決め方）。"""
    d = hi - lo; c = (lo + hi) / 2
    if n > 200: return "本体"
    if hi[2] < 0.12: return "脚"
    if d[0] > 0.7: return "窓の中の面（重なった1枚）" if n <= 2 else "窓の枠と中の面"
    if d[0] > 0.5: return "取り出し口のふた"
    if c[2] < 0.6: return "右下の小さい口（返却口）"
    if d[0] < 0.05 and d[2] < 0.05 and n == 28: return "丸いボタン"
    if c[2] > 0.95: return "右の板のボタン"
    if c[0] < 0.26: return "お札の入口"
    return "硬貨の入口"


def depth_report(ob):
    """正面から（横 2cm・縦 2cm おき）の光線で、窓の中・取り出し口・枠の前の面の奥行き（本体の正面の面＝0、奥が正。mm）。"""
    tri, co = T3.tri_arrays(ob); bvh = BVHTree.FromPolygons(co.tolist(), tri.tolist(), all_triangles=True)
    def y(x, z):
        loc, nor, i, d = bvh.ray_cast(Vector((x, -3, z)), Vector((0, 1, 0))); return None if loc is None else loc.y
    front = np.median([y(x, 0.2) for x in np.arange(-0.4, 0.41, 0.1)])
    g = lambda xs, zs: np.array([(y(x, z) - front) * 1000 for x in xs for z in zs if y(x, z) is not None])
    win = g(np.arange(-0.44, 0.25, 0.02), np.arange(1.00, 1.83, 0.02))
    fr = g([-0.478], np.arange(1.0, 1.8, 0.05))
    out = {"front_y": round(float(front), 4), "window_mm": {"min": round(float(win.min()), 1), "median": round(float(np.median(win)), 1), "max": round(float(win.max()), 1)},
           "frame_mm": round(float(np.median(fr)), 1), "window_behind_frame_mm": round(float(np.median(win) - np.median(fr)), 1)}
    prof = []
    for z in np.arange(0.30, 0.62, 0.02):
        v = y(-0.10, z); prof.append([round(float(z), 2), round((v - front) * 1000, 1)])
    out["tray_profile_x-0.10_z_mm"] = prof
    return out


# ---------------------------------------------------------------- 2. 形の直し
def _back(bvh, o, D):
    loc, nor, i, dist = bvh.ray_cast(Vector(o), D)
    return loc is not None and nor.dot(D) > 0.05


def visible_back(ob, step=0.01):
    """外から（T3.VIEW_DIRS の 124方向）step おきの視線で、最初に当たった面が裏向きの回数（面ごと）。★視線とほぼ平行（3°未満）な面は数えない（箱の平らな側面に、真横の視線がかすって当たるため。その数は edge に入れる）。0.5mm ずらした 4本のうち3本以上でも裏が見えるときだけ数える（面の継ぎ目を、視線がすり抜けた物を除く）。"""
    tri, co = T3.tri_arrays(ob); bvh = BVHTree.FromPolygons(co.tolist(), tri.tolist(), all_triangles=True)
    cnt = {}; n = hit = edge = 0
    for yaw, pitch in T3.VIEW_DIRS:
        a_, p = math.radians(yaw), math.radians(pitch)
        d = np.array([math.sin(a_) * math.cos(p), math.cos(a_) * math.cos(p), math.sin(p)])
        u = np.array([math.cos(a_), -math.sin(a_), 0.0]); v = np.cross(u, d)
        pu, pv = co @ u, co @ v; D = Vector(-d); o0 = d * 6.0
        for s in np.arange(pu.min(), pu.max(), step):
            for t in np.arange(pv.min(), pv.max(), step):
                n += 1; loc, nor, i, dist = bvh.ray_cast(Vector(o0 + u * s + v * t), D)
                if loc is not None:
                    hit += 1; q = nor.dot(D)
                    if q > 0.05 and sum(_back(bvh, o0 + u * (s + a) + v * (t + b), D) for a, b in ((4e-4, 3e-4), (-4e-4, 3e-4), (3e-4, -4e-4), (-3e-4, -4e-4))) >= 3:
                        cnt[i] = cnt.get(i, 0) + 1
                    elif q > 0:
                        edge += 1
    return cnt, edge, n, hit


def repair(ob):
    rec = {}; me = ob.data; t1 = time.time()
    fc, _ = components(ob); parts = describe(ob, fc); R["components"] = parts
    seen, allb, n, hit = visible_back(ob)
    nm = {p["id"]: p["name"] for p in parts}
    rec["seen_back_before"] = {"rays": n, "hit": hit, "edge_on": allb, "back": int(sum(seen.values())), "by_part": {}}
    for f, c in seen.items():
        k = nm[fc[f]]; rec["seen_back_before"]["by_part"][k] = rec["seen_back_before"]["by_part"].get(k, 0) + c
    # a. 重なった窓の面を除く（★かたまりごとの向きは直さない：お札の入口の1つは体積が負だが、向きを逆にすると、裏が見える視線が 1,335 → 2,300 に増えた。前の2面だけが裏を向いていた）
    dup = [p["id"] for p in parts if p["name"].startswith("窓の中の面")]
    assert len(dup) == 1, "重なった窓の面が1つでない"
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    lay = bm.faces.layers.int.get("part") or bm.faces.layers.int.new("part")
    for f in bm.faces:
        f[lay] = int(fc[f.index])
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[lay] in dup], context='FACES')
    bm.to_mesh(me); bm.free(); me.update()
    rec["removed_window_plate_tris"] = int((fc == dup[0]).sum())
    # b. 裏だけが見える面に、裏側の面を足す（0.5mm 後ろ）
    rec["backfaces"] = []
    for rnd in range(3):
        seen, allb, n, hit = visible_back(ob); F = AP.face_arrays(ob); part = T3.get_part(ob)
        r_ = {"round": rnd, "back_rays": int(sum(seen.values())), "edge_on": allb, "faces": len(seen), "where": [[nm[int(part[f])], c, F["cen"][f].round(2).tolist()] for f, c in sorted(seen.items(), key=lambda kv: -kv[1])[:6]]}
        rec["backfaces"].append(r_)
        if not seen or rnd == 2:
            break
        bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); uvl = bm.loops.layers.uv.active; lay = bm.faces.layers.int["part"]; vm = {}
        for i in list(seen):
            f = bm.faces[i]; q = []
            for l in f.loops:
                if l.vert.index not in vm:
                    vm[l.vert.index] = bm.verts.new(l.vert.co - Vector(F["nrm"][i]) * 0.0005)
                q.append((vm[l.vert.index], l[uvl].uv.copy()))
            q = q[::-1]; g = bm.faces.new([v for v, _ in q]); g.smooth = True; g[lay] = f[lay]; g.material_index = 0
            for l, (_, uv) in zip(g.loops, q):
                l[uvl].uv = uv
            bm.faces.ensure_lookup_table()
        r_["added"] = len(seen)
        bm.to_mesh(me); bm.free(); me.update()
    L.smooth_by_angle(ob, AP.SMOOTH); me.update()
    rec["tris_after"] = len(me.polygons); rec["seconds"] = round(time.time() - t1, 1)
    R["repair"] = rec
    L.log("形の直し：", json.dumps(rec, ensure_ascii=False))
    return nm


# ---------------------------------------------------------------- 4・5. 役割と、色の直し
def classify(rgb4, pos4, own4, part, window, nm):
    """点ごとの色の組と、直した色。window：窓の中の面か（面ごと）。"""
    h, s, v = AP.hsv(rgb4); ok = own4 >= 0; f = np.maximum(own4, 0)
    p4 = np.where(ok, part[f], -1); w4 = ok & window[f]; r, b = rgb4[..., 0], rgb4[..., 2]; g = rgb4[..., 1]
    role = np.full(own4.shape, WHITE, dtype=np.int32)
    # 窓の外
    cy = (s >= 0.10) & (h >= 160) & (h < 197); bl = (s >= 0.35) & (h >= 197) & (h < 245)
    role = np.where(cy, np.where(s >= 0.36, CYAN, CYAN2), role)
    role = np.where((s >= 0.10) & (s < 0.35) & (h >= 197) & (h < 225) & (v > 0.75), CYAN2, role)          # 屋根の上の、うすい水色
    role = np.where(bl, np.where(s >= 0.80, BLUE, BLUE2), role)                                          # 2つの波が半透明に重なった所（右の側面など）は s 0.45〜0.75
    role = np.where((s >= 0.035) & (s < 0.10) & (h >= 200) & (h < 260) & (v > 0.85), WHITE2, role)
    role = np.where((s < 0.20) & (v >= 0.42) & (v < 0.80), METAL, role)
    role = np.where(v < 0.42, DARK, role)
    # 窓の中
    col = (s > 0.38) & (v > 0.45)       # ★薄いボトルは、いちばん左の列だけ（ほかの列では、橙のボトルの縁の混ざった色が、茶の1ドットになった）
    wr = np.where(v >= 0.725, SHELF, WALL)
    wr = np.where((r - b > 0.02) & (v > 0.5) & (pos4[..., 0] < -0.352), np.where(g >= r, GHOST2, GHOST1), wr)
    wr = np.where(col & ((h < 18) | (h > 335)), RED, wr); wr = np.where(col & (h >= 18) & (h < 60), ORANGE, wr)
    wr = np.where(col & (h >= 80) & (h < 170), GREEN, wr); wr = np.where(col & (h >= 190) & (h < 250), BBLUE, wr)
    wr = np.where((v < 0.50) & (s < 0.25), SHELFBTN, wr)
    role = np.where(w4, wr, role)
    # 小さい部品：まわりの青・水色・白が側面に写った点を、その部品の色にする
    out = rgb4.copy(); rec = []
    for c, name in nm.items():
        m = ok & (p4 == c) & ~w4
        if not m.any() or name in ("本体", "取り出し口のふた"):
            continue
        main = METAL if "ボタン" in name else DARK
        good = m & (role == main)
        if not good.any():
            rec.append({"part": name, "id": int(c), "points": int(m.sum()), "fixed": 0, "note": "この部品の色の点がない"}); continue
        ref = np.median(rgb4[good], axis=0)
        keep = (role == DARK) | (role == METAL)
        if name == "硬貨の入口":          # つまみの輪の明るい灰は、金属
            role = np.where(m & (role == WHITE), METAL, role); keep |= m & (role == METAL)
        if main == METAL:
            keep &= role == METAL
        bad = m & ~keep
        out[bad] = ref; role = np.where(bad, main, role)
        rec.append({"part": name, "id": int(c), "points": int(m.sum()), "fixed": int(bad.sum()), "color": T3.hexc(ref)})
    R["edge_color_fix"] = rec
    return role, out, p4


def smooth_roles(role, cov, col):
    """組の境をならす：8つのとなりのうち5つ以上が同じ別の組なら、その組にする（ai_pixel_t3.roles_and_colors と同じ決まり）。★偶数の行・奇数の行を順に直す（1ドットおきの、くしの歯のような縁が、入れ替わるだけにならないように）。★塗装の組どうしだけ（窓の中・枠・硬貨の入口までならすと、1ドットのすき間や棚のボタンが消えた）。"""
    D8 = ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)); H, W = role.shape; yy = np.arange(H)[:, None]; n_all = 0
    for parity in (0, 1, 0, 1):
        nb = np.stack([np.roll(role, d, (0, 1)) for d in D8]); cnt = np.stack([(nb == i).sum(0) for i in range(len(GROUPS))]); top = cnt.argmax(0)
        ch = cov & np.isin(role, PAINTS) & np.isin(top, PAINTS) & (cnt.max(0) >= 5) & (top != role) & (yy % 2 == parity); n_all += int(ch.sum())
        acc = np.zeros_like(col); nn = np.zeros((H, W), dtype=np.float32)
        for d in D8:
            ok = np.roll(role, d, (0, 1)) == top; acc += np.roll(col, d, (0, 1)) * ok[..., None]; nn += ok
        col = np.where(ch[..., None], acc / np.maximum(nn, 1)[..., None], col); role = np.where(ch, top, role)
    R["role_smooth_px"] = n_all
    return role, col


def bias(cnt):
    """★ほぼ半々のドット（16点のうち 8〜9点）は、窓の中の面・棚の板の側にする（同じ縁が、1ドットおきに出入りして、くしの歯のようになったため。缶と缶の間の1ドットのすき間も残る）。"""
    c = cnt.astype(np.float32)
    for i in (WALL, SHELF):
        c[..., i] += np.where(c[..., i] > 0, 1.5, 0)
    return c


def align_window(lite, window, own4, role4, W, H):
    """★窓の中の面の島を、1/4ドット単位でずらして、ドットの格子を、缶と棚の縁に合わせる（1つの組で塗れる割合の平均が、いちばん高い位置）。"""
    SS = AP.SS; best = None
    m = (own4 >= 0) & window[np.maximum(own4, 0)]; r4 = np.where(m, role4, -1); rec = {}
    for dy in (-1, 0, 1, 2):
        for dx in (-1, 0, 1, 2):
            q = np.roll(r4, (-dy, -dx), (0, 1)).reshape(H, SS, W, SS); cnt = np.stack([(q == i).sum((1, 3)) for i in range(len(GROUPS))], -1); full = cnt.sum(-1) == SS * SS
            sc = float((cnt.max(-1)[full] / SS ** 2).mean()); rec["%d,%d" % (dx, dy)] = round(sc, 4)
            if best is None or sc > best[0]:
                best = (sc, dx, dy)
    bm = bmesh.new(); bm.from_mesh(lite.data); bm.faces.ensure_lookup_table(); uvl = bm.loops.layers.uv.active
    for isl in L._islands(bm):
        if any(window[f.index] for f in isl):
            for f in isl:
                for l in f.loops:
                    l[uvl].uv.x -= best[1] / SS / W; l[uvl].uv.y -= best[2] / SS / H
    bm.to_mesh(lite.data); bm.free(); lite.data.update()
    R["window_align"] = {"shift_quarter_dots": [-best[1], -best[2]], "score_before_after": [rec["0,0"], round(best[0], 4)]}
    L.log("窓の格子：", R["window_align"])


def vote(rgb4, own4, role4, pos4, W, H):
    """ドットごとの組（16点の多数決。覆われた点だけ）と、その組の点だけの平均の色。1画素のかけらは、となりの多い組に。"""
    SS = AP.SS; n = len(GROUPS); cov4 = own4 >= 0
    r4 = np.where(cov4, role4, -1).reshape(H, SS, W, SS)
    cnt = np.stack([(r4 == i).sum((1, 3)) for i in range(n)], -1); ncov = cnt.sum(-1); cov = ncov > 0
    role = np.where(cov, bias(cnt).argmax(-1), -1)
    c4 = rgb4.reshape(H, SS, W, SS, 3); cv = cov4.reshape(H, SS, W, SS)
    plain = (c4 * cv[..., None]).sum((1, 3)) / np.maximum(ncov, 1)[..., None]
    sel = r4 == role[:, None, :, None]
    col = (c4 * sel[..., None]).sum((1, 3)) / np.maximum(sel.sum((1, 3)), 1)[..., None]
    pos = (pos4.reshape(H, SS, W, SS, 3) * cv[..., None]).sum((1, 3)) / np.maximum(ncov, 1)[..., None]
    role, col = smooth_roles(role, cov, col)
    R["role_px"] = {GROUPS[i]["name"]: int((role == i).sum()) for i in range(n)}
    return role, cov, plain, col, pos


# ---------------------------------------------------------------- 6. 色（車の新エの t2_colors と同じ手順。段の幅に下限）
def band_colors(col, role, cov, pos, nrm):
    H, W = role.shape; lab = np.full((H, W), -1, dtype=np.int32); pal = []; rec = []
    for gi, g in enumerate(GROUPS):
        m = cov & (role == gi)
        if not m.any():
            continue
        cb = T3.blur3d(col, m, g["blur"], pos, nrm); Lb = np.maximum(AP.luma(cb), 1e-4)
        Lref = float(np.median(Lb[m])); Lc = Lref + (Lb - Lref) * CONTRAST
        lo, hi = np.percentile(Lc[m], T3.BAND_Q[0]), np.percentile(Lc[m], T3.BAND_Q[1])
        k = max(1, min(g["k"], int(math.ceil((hi - lo) / MIN_STEP)))); step = max((hi - lo) / k, 1e-4)
        band = np.clip(np.floor((Lc - lo) / step), 0, k - 1).astype(np.int32); chroma = cb / Lb[..., None]; start = len(pal)
        for j in range(k):
            mj = m & (band == j)
            if mj.any():
                c = np.clip(np.median(chroma[mj], axis=0) * (lo + (j + 0.5) * step), 0, 1); lab[mj] = len(pal); pal.append(c)
        rec.append({"name": g["name"], "px": int(m.sum()), "k_max": g["k"], "colors": len(pal) - start, "step": round(float(step), 4), "band_lo_hi": [round(float(lo), 3), round(float(hi), 3)],
                    "blur": g["blur"], "palette": [T3.hexc(c) for c in pal[start:]]})
    pal = np.array(pal, dtype=np.float32)
    lab, iso = AP.clean_isolated(lab, np.where(cov, role, -1), H, W)
    res = np.zeros((H, W, 3), dtype=np.float32); c2 = lab >= 0; res[c2] = pal[lab[c2]]
    R["groups"] = rec; R["isolated_px"] = iso; R["colors_total"] = int(len(np.unique(lab[c2])))
    L.log("色の数：", [(r["name"], r["colors"]) for r in rec], "合わせて", R["colors_total"])
    return res, c2


def face_slots(own4, role4, part, nm, nf):
    """面ごとの材質の枠：かたまりで決める。本体は、面を塗る点の多い組（ほとんどが暗い所だけ、黒い樹脂）。"""
    m = own4 >= 0; dark = np.bincount(own4[m], weights=(role4[m] == DARK), minlength=nf) / np.maximum(1, np.bincount(own4[m], minlength=nf))
    out = np.zeros(nf, dtype=np.int64)
    for c, name in nm.items():
        out[part == c] = SLOTS.index("Paint" if name in ("本体", "取り出し口のふた") else "Metal" if "ボタン" in name else "Trim")
    out[(out == 0) & (dark > 0.5)] = SLOTS.index("Trim")
    return out


def weighted_normals(o):
    """★面の広さで重みを付けた法線（折れ 36° を越える辺は分ける）。広い面（0.05㎡ 以上）の角の法線が、面の向きからずれる角の最大を、前と後で測る。"""
    def worst():
        F = AP.face_arrays(o); cn = np.array([tuple(c.vector) for c in o.data.corner_normals]).reshape(-1, 3, 3)
        d = np.degrees(np.arccos(np.clip((cn * F["nrm"][:, None]).sum(-1), -1, 1))); big = F["area"] > 0.05
        return round(float(d[big].max()), 2)
    a = worst()
    md = o.modifiers.new("wn", 'WEIGHTED_NORMAL'); md.mode = 'FACE_AREA'; md.weight = 100; md.keep_sharp = True
    L.apply_modifiers(o); o.data.update()
    R["normals"] = {"how": "自分の形（36°で分け、面の広さで重み）", "big_face_corner_dev_deg_before": a, "after": worst()}
    L.log("法線：", R["normals"])


VIEWS = [(215, 20, 5.0, (0, 0, 0.95), 70), (145, 20, 5.0, (0, 0, 0.95), 70), (35, 20, 5.0, (0, 0, 0.95), 70), (325, 20, 5.0, (0, 0, 0.95), 70), (180, 0, 5.0, (0, 0, 0.97), 80), (180, 0, 5.0, (0.1, 0, 0.95), 200)]


def show(o, path):
    img = bpy.data.images.load(path)
    for m in o.data.materials:
        nt = m.node_tree; nt.nodes.clear()
        o3 = nt.nodes.new("ShaderNodeOutputMaterial"); t3 = nt.nodes.new("ShaderNodeTexImage"); t3.image = img; t3.interpolation = 'Closest'
        bs = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(t3.outputs[0], bs.inputs[0]); nt.links.new(bs.outputs[0], o3.inputs[0]); nt.nodes.active = t3


def main():
    ob, base = import_glb()
    T3.BASE_RGB = AP.image_rgb(base)
    R["orig_tris"] = len(ob.data.polygons)
    chk, bvh, *_ = T3.checks(ob); R["check_orig"] = chk
    L.log("確かめ：", {k: v for k, v in chk.items() if k != "components_list"})
    R["depth_before"] = depth_report(ob)
    if STAGEDIR:
        os.makedirs(STAGEDIR, exist_ok=True); T3.show_base(ob, base); AP.render_views([ob], os.path.join(STAGEDIR, NAME + "_0_glb_views.png"), VIEWS, size=(700, 800))
    nm = repair(ob)
    chk2, *_ = T3.checks(ob); R["check_repaired"] = chk2; R["depth_after"] = depth_report(ob)
    L.log("直したあと：", {k: v for k, v in chk2.items() if k not in ("components_list", "intersect_where")}, R["depth_after"])
    # 面がどこに使われているか（直す前の三角形）
    use = {}
    for p in R["components"]:
        use[p["name"]] = use.get(p["name"], 0) + p["tris"]
    R["tris_by_part"] = use
    lite, W, H = T3.build_lite(ob)
    part = T3.get_part(lite); F = AP.face_arrays(lite)
    winpart = [c for c, n in nm.items() if n == "窓の枠と中の面"][0]
    ywin = R["depth_after"]["front_y"] + R["depth_after"]["window_mm"]["median"] / 1000
    window = (part == winpart) & (F["nrm"][:, 1] < -0.9) & (np.abs(F["cen"][:, 1] - ywin) < 0.004)
    R["window"] = {"tris": int(window.sum()), "area_m2": round(float(F["area"][window].sum()), 3), "size_m": (F["co"][np.unique(F["tri"][window])].max(0) - F["co"][np.unique(F["tri"][window])].min(0)).round(3).tolist()}
    # 窓の枠の奥に隠れた、本体の側の窓の面（外からは見えない）。色の組だけ、窓の中と同じに分ける（塗装の組に、缶の色が混ざらないように）
    c = F["cen"]; hidden = ~window & (F["nrm"][:, 1] < -0.9) & (c[:, 1] > R["depth_after"]["front_y"] + 0.008) & (c[:, 2] > 0.95) & (c[:, 0] < 0.32)
    R["hidden_window_tris"] = int(hidden.sum())
    own4 = T3.raster_faces(lite, W, H, AP.SS)
    rgb4, cov4, pos4, nrm = T3.transfer(ob, lite, own4, W, H)
    role4, rgb4b, p4 = classify(rgb4, pos4, own4, part, window | hidden, nm)
    align_window(lite, window, own4, role4, W, H)
    own4 = T3.raster_faces(lite, W, H, AP.SS); rgb4, cov4, pos4, nrm = T3.transfer(ob, lite, own4, W, H); role4, rgb4b, p4 = classify(rgb4, pos4, own4, part, window | hidden, nm)
    if A.get("dump"):
        np.savez_compressed(A["dump"], rgb4=rgb4, own4=own4, pos4=pos4, role4=role4, window=window, part=part)
    role, cov, plain, col, pos = vote(rgb4b, own4, role4, pos4, W, H)
    tex, cov2 = band_colors(col, role, cov, pos, nrm)
    texdir = A["texdir"]; os.makedirs(texdir, exist_ok=True)
    tf, _ = L.dilate_fill(tex, cov2, steps=6); p3 = os.path.join(texdir, NAME + ".png"); L.save_png(p3, tf)
    R["texture"] = {"file": os.path.basename(p3), "size": [W, H]}
    slot = face_slots(own4, role4, part, nm, len(part)); slot[window] = SLOTS.index("Window")
    lite.data.materials.clear()
    for n in SLOTS:
        lite.data.materials.append(L.ensure_material(n))
    lite.data.polygons.foreach_set("material_index", slot); lite.data.update()
    R["slot_tris"] = {n: int((slot == i).sum()) for i, n in enumerate(SLOTS)}
    weighted_normals(lite)
    if STAGEDIR:
        ob.hide_render = True; show(lite, p3); AP.render_views([lite], os.path.join(STAGEDIR, NAME + "_1_views.png"), VIEWS, size=(700, 800))
    R["check_lite_final"] = AP.topo_check(lite)
    lite.name = "Body"; lite.data.name = "Body"
    L.export_fbx(A["fbx"], [lite]); R["fbx"] = os.path.basename(A["fbx"])
    R["seconds"] = round(time.time() - t0, 1)
    L.write_json(A["report"], R)
    L.log("終わり %.1f 秒" % R["seconds"])


if A.get("stage") == "VEND":
    main()
