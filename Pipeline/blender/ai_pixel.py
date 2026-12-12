# -*- coding: utf-8 -*-
"""
2026-12-12 Phase 2 AIの形の試し（車1台）：AI の色を下絵にして、ドット絵に直す。
（ai_shape_import.py を写して作った、新しい名前のスクリプト。ai_shape_import.py の出力は変えない）

  --stage A：色つきの GLB を、前回と同じ向き・同じ倍率で取り込み、「AI色そのまま」（元の形 128,442・元の UV・色の絵だけ）を書き出す。
             色の絵を調べる（UV の 1m あたりのドット数、絵に入った光と影、文字のような模様）。
  --stage B：形を軽くし（Decimate）、展開を作り直し（1m＝64ドット。今の車と同じ layout_uv）、元の色を軽い形へ焼き、ドット絵に直す（AIドット絵）。
    1. Decimate（UV なしで、三角形 14,000。前回の軽い版と同じ作り）
    2. 展開：面の組（右左前後上下）をとなりとの多数決で3回ならす → 組の境と 50° の折れで島を切る →
       島ごとに CONFORMAL と MINIMUM_STRETCH で開き、±10% を外れる面積の少ないほうを使う → 外れの多い島は長い向きの中央で2つに切って開き直す（4回まで）
       → pcl_lib.layout_uv（島ごとに 1m＝64ドット、格子を車の向きに）
    3. 焼く：元の形（色の絵だけ）→ 軽い形、EMIT、1ドットを 4×4 で焼く。軽い形の位置・法線・折れ（Bevel と pointiness）も焼く
    4. 役割：4×4 の点ごとに色と位置で決め、ドットごとに多数決（色は多い役割の点だけの平均）→ 1画素のかけらを除く → 境をならす（8つのうち5つ）
    5. 組ごと（塗装・窓・黒い樹脂・タイヤ・灯りの赤・灯りの白・金属）：ならす → 明暗を弱める → 段にする → 色みは組の中央値1つ → k平均
       ナンバーの板は1色。縁の線は塗装の折れだけ（明るい色・暗い色を1つずつ足す）。1画素のかけらと、塗装・尾灯の 3画素以下のまとまりを除く
    6. 材質の枠：面ごとに、UV の中心のドットの役割。法線は元の形から写す（面と逆を向く角は自分の法線）

使い方（PixelCityLab のフォルダから。Blender の設定を読まない・変えない。アドオンは足さない）：
  blender --background --factory-startup --python Pipeline/blender/ai_pixel.py -- --stage A|B --glb <GLB> \
    --fbx <FBX> --texdir <絵のフォルダ> --name <名前> --report <JSON> [--stagedir <確かめの画像のフォルダ>]

決まり：
- GLB は読むだけ（上書きしない）。金属とざらつきの絵・細かい凹凸の絵は使わない（色の絵だけ）。
- 向き・倍率・原点は ai_shape_import.py と同じ（Z のまわりに −90°、長さを 4.781m に、前後左右は外枠の中心、上下は いちばん低い所＝0）。
- 法線：角度で分けて付け直す（36°。今の車と同じ）。GLB の頂点は UV の継ぎ目で分かれているので、先に同じ位置の頂点をまとめる（UV は面の角ごとに残る）。
- 材質の枠：面ごとに、役割（Paint・Glass・Trim・Light・Wheel・Rim など。今の車と同じ名前）を色と位置から決めて分ける。
  Unity では、今の車と同じ標準の材質（役割ごとのつや）に、それぞれの絵を貼る。
"""
import os, sys, math, json, time, shutil
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
import pcl_lib as L

A = L.parse_args()
STAGE = A.get("stage", "A").upper()
GLB = A["glb"]
LENGTH = float(A.get("length", "4.781"))
SMOOTH = float(A.get("smooth_deg", "36"))
NAME = A.get("name", "Sport01_AI_Tex" if STAGE == "A" else "Sport01_AI_Pix")
STAGEDIR = A.get("stagedir")
R = {"glb": os.path.basename(GLB), "stage": STAGE, "name": NAME}
t0 = time.time()

# 車輪（ai_shape_import.py の記録。Sport01_AI_report.json）：中心の前後 y・高さ z、半径、車輪の外の面の |x|
WHEELS = [(+1.434, 0.389), (-1.352, 0.387)]
WHEEL_R = 0.387
WHEEL_X = (0.55, 0.98)   # 車輪がある |x| の範囲（タイヤの幅の内側〜外の面 0.88 の外。タイヤの肩が入るように広め）


# ---------------------------------------------------------------- 取り込み（ai_shape_import.py と同じ）
def import_glb():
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
    me = ob.data
    co0 = np.array([tuple(v.co) for v in me.vertices])
    R["glb_in_blender"] = {"verts": len(co0), "tris": len(me.polygons), "uv_layers": [u.name for u in me.uv_layers],
                           "min": co0.min(0).round(4).tolist(), "max": co0.max(0).round(4).tolist()}
    # 色の絵（Base Color につながる画像）
    mat = me.materials[0]
    base = None
    for l in mat.node_tree.links:
        if l.to_node.type == 'BSDF_PRINCIPLED' and l.to_socket.name == "Base Color" and l.from_node.type == 'TEX_IMAGE':
            base = l.from_node.image
    assert base is not None, "色の絵が見つからない"
    R["base_image"] = {"name": base.name, "size": list(base.size), "format": base.file_format}
    # 向き・倍率・原点
    me.transform(Matrix.Rotation(-math.pi / 2, 4, 'Z'))
    co = np.array([tuple(v.co) for v in me.vertices]); mn, mx = co.min(0), co.max(0)
    s = LENGTH / (mx[1] - mn[1])
    me.transform(Matrix.Scale(s, 4))
    co = np.array([tuple(v.co) for v in me.vertices]); mn, mx = co.min(0), co.max(0)
    me.transform(Matrix.Translation(Vector((-(mn[0] + mx[0]) / 2, -(mn[1] + mx[1]) / 2, -mn[2]))))
    # UV の継ぎ目で分かれた頂点をまとめる（UV は面の角ごとに残る）。GLB の法線は捨て、角度で付け直す
    bm = bmesh.new(); bm.from_mesh(me)
    nv = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6)
    bm.to_mesh(me); bm.free()
    if me.has_custom_normals:
        with bpy.context.temp_override(object=ob, active_object=ob):
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
    R["custom_normals_after_clear"] = bool(me.has_custom_normals)
    L.smooth_by_angle(ob, SMOOTH)
    me.update()
    co = np.array([tuple(v.co) for v in me.vertices]); mn, mx = co.min(0), co.max(0)
    R["scale"] = round(s, 5)
    R["merged_verts"] = [nv, len(me.vertices)]
    R["dims_m"] = {"length": round(mx[1] - mn[1], 4), "width": round(mx[0] - mn[0], 4), "height": round(mx[2] - mn[2], 4)}
    L.log("倍率 %.4f、長さ %.3f 幅 %.3f 高さ %.3f m、頂点 %d → %d（まとめた）、三角形 %d" % (s, mx[1] - mn[1], mx[0] - mn[0], mx[2] - mn[2], nv, len(me.vertices), len(me.polygons)))
    return ob, base


def image_rgb(img):
    a = L.image_array(img)   # 下の行から、0〜1。sRGB の画像は Blender が線形に直さず、そのまま（pixels は表示用の値）
    return a[..., :3].copy()


# ---------------------------------------------------------------- 面ごとの値（UV の中心で色を取る）
def face_arrays(ob):
    me = ob.data
    nf = len(me.polygons)
    tri = np.zeros(nf * 3, dtype=np.int64); me.polygons.foreach_get("vertices", tri)   # 三角形だけの形
    tri = tri.reshape(nf, 3)
    co = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    uv = np.zeros(len(me.loops) * 2); me.uv_layers.active.data.foreach_get("uv", uv); uv = uv.reshape(nf, 3, 2)
    nrm = np.zeros(nf * 3); me.polygons.foreach_get("normal", nrm); nrm = nrm.reshape(nf, 3)
    P = co[tri]                                    # (nf, 3, 3)
    area = 0.5 * np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1)
    uva = 0.5 * np.abs((uv[:, 1, 0] - uv[:, 0, 0]) * (uv[:, 2, 1] - uv[:, 0, 1]) - (uv[:, 2, 0] - uv[:, 0, 0]) * (uv[:, 1, 1] - uv[:, 0, 1]))
    return {"tri": tri, "co": co, "uv": uv, "nrm": nrm, "cen": P.mean(1), "area": area, "uva": uva}


def sample(img_rgb, uv):
    H, W = img_rgb.shape[:2]
    x = np.clip((uv[..., 0] * W).astype(int), 0, W - 1); y = np.clip((uv[..., 1] * H).astype(int), 0, H - 1)
    return img_rgb[y, x]


def hsv(rgb):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(-1); mn = rgb.min(-1); d = mx - mn
    h = np.zeros_like(mx)
    m = d > 1e-6
    rr = m & (mx == r); gg = m & (mx == g) & ~rr; bb = m & ~rr & ~gg
    h[rr] = ((g - b)[rr] / d[rr]) % 6; h[gg] = (b - r)[gg] / d[gg] + 2; h[bb] = (r - g)[bb] / d[bb] + 4
    h = h * 60.0
    s = np.where(mx > 1e-6, d / np.maximum(mx, 1e-6), 0)
    return h, s, mx


def luma(rgb):
    return rgb @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)


def in_wheel(p, extra=0.0):
    """位置 p（…,3）が、車輪の円柱の中か。"""
    ax = np.abs(p[..., 0])
    m = np.zeros(p.shape[:-1], dtype=bool)
    for (yc, zc) in WHEELS:
        rr = np.hypot(p[..., 1] - yc, p[..., 2] - zc)
        m |= (rr <= WHEEL_R + extra) & (ax >= WHEEL_X[0]) & (ax <= WHEEL_X[1])
    return m, ax


ROLE_NAMES = ["Paint", "Glass", "Trim", "Light", "Bumper", "Wheel", "Under", "Chrome", "Rim", "Brake"]   # BlenderCars.Roles と同じ順
RI = {n: i for i, n in enumerate(ROLE_NAMES)}


def classify(rgb, pos, nrm):
    """★役割を、色（HSV）と位置から決める（塊A で絵を見て決めた。数字は report に残す）。
    青＝塗装、暗い（窓の高さ）＝窓、暗い（それ以外）＝黒い樹脂、車輪の中の暗い＝タイヤ、車輪の中の明るい灰＝ホイール、
    赤・橙＝灯り、とても明るい白（前と後ろの灯りの高さ）＝灯り、明るい灰（車輪の外）＝めっき。"""
    h, s, v = hsv(rgb)
    x, y, z = pos[..., 0], pos[..., 1], pos[..., 2]
    wm, ax = in_wheel(pos, CL["wheel_extra"])
    role = np.full(rgb.shape[:-1], RI["Paint"], dtype=np.int32)
    blue = (h >= 190) & (h <= 250) & (s >= CL["paint_s"]) & (v >= CL["paint_v"])
    dark = v < CL["dark_v"]
    grayish = s < CL["gray_s"]
    red = ((h < 25) | (h > 335)) & (s > 0.45) & (v > 0.25)
    white = (v > CL["white_v"]) & (s < 0.25)
    glass_zone = (z > CL["belt_z"]) & ~wm
    role = np.where(blue, RI["Paint"], role)
    role = np.where(~blue & dark & glass_zone, RI["Glass"], role)
    role = np.where(~blue & dark & ~glass_zone, RI["Trim"], role)
    role = np.where(~blue & wm & (v < CL["tyre_v"]), RI["Wheel"], role)
    role = np.where(~blue & wm & (v >= CL["tyre_v"]) & grayish, RI["Rim"], role)
    role = np.where(~blue & ~wm & ~dark & grayish & ~white, np.where(glass_zone, RI["Glass"], RI["Chrome"]), role)
    role = np.where(red, RI["Light"], role)
    lamp_zone = ((y > CL["front_lamp_y"]) | (y < CL["rear_lamp_y"])) & (z > 0.45) & (z < 1.0) & (np.abs(x) > 0.25)
    role = np.where(white & ~wm & lamp_zone, RI["Light"], role)
    role = np.where(white & ~wm & ~lamp_zone & ~blue, np.where(glass_zone, RI["Glass"], RI["Chrome"]), role)
    return role


CL = {"paint_s": 0.30, "paint_v": 0.12, "dark_v": 0.22, "gray_s": 0.28, "white_v": 0.78, "belt_z": 0.86, "tyre_v": 0.30,
      "front_lamp_y": 1.70, "rear_lamp_y": -1.95, "wheel_extra": 0.04}


# ---------------------------------------------------------------- 確かめの画像（Workbench、色の絵そのまま、光なし）
def render_views(obs, path, views, size=(640, 400), img_node_mat=None):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading
    sh.light = 'FLAT'; sh.color_type = 'TEXTURE'
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    sc.world = sc.world or bpy.data.worlds.new("World")
    sc.render.image_settings.file_format = 'PNG'
    cam_data = bpy.data.cameras.get("pcl_cam") or bpy.data.cameras.new("pcl_cam")
    cam = bpy.data.objects.get("pcl_cam") or bpy.data.objects.new("pcl_cam", cam_data)
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    sc.camera = cam
    tiles = []
    tmp = os.path.join(os.path.dirname(path), "_tmp_view.png")
    for (yaw, pitch, dist, focus, lens) in views:
        cam_data.lens = lens
        f = Vector(focus)
        d = Vector((math.sin(math.radians(yaw)) * math.cos(math.radians(pitch)), math.cos(math.radians(yaw)) * math.cos(math.radians(pitch)), math.sin(math.radians(pitch))))
        cam.location = f + d * dist
        cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        tiles.append(L.load_png(tmp)[..., :3])
    os.remove(tmp)
    cols = 2
    rows = (len(tiles) + cols - 1) // cols
    H, W = tiles[0].shape[:2]
    sheet = np.ones((rows * H, cols * W, 3), dtype=np.float32)
    for i, t in enumerate(tiles):
        r_ = rows - 1 - i // cols; c_ = i % cols
        sheet[r_ * H:(r_ + 1) * H, c_ * W:(c_ + 1) * W] = t
    L.save_png(path, sheet)


VIEWS_CAR = [
    (35, 20, 7.5, (0, 0, 0.6), 50),      # 斜め前（右の側面＝元の絵の側。前は +Y、yaw は +Y から +X へ）
    (-35, 20, 7.5, (0, 0, 0.6), 50),     # 斜め前（左の側面）
    (0, 8, 4.2, (0, 0, 0.55), 50),       # 正面
    (180, 8, 4.2, (0, 0, 0.55), 50),     # 後ろ
    (90, 5, 7.5, (0, 0, 0.6), 50),       # 右の真横
    (215, 25, 7.5, (0, 0, 0.6), 50),     # 斜め後ろ（左）
]


# ======================================================================== 塊A
def stage_a():
    ob, base = import_glb()
    me = ob.data
    rgb = image_rgb(base)
    Himg, Wimg = rgb.shape[:2]
    F = face_arrays(ob)
    # ---- UV の 1m あたりのドット数（三角形ごと：√(UV の面積（画素²）÷ 面の広さ（m²））。面積で重みを付けた分位）
    ok = F["area"] > 1e-8
    dens = np.sqrt(F["uva"][ok] * Wimg * Himg / F["area"][ok]); w = F["area"][ok]
    def wq(vals, wts, qs):
        o = np.argsort(vals); v_ = vals[o]; c_ = np.cumsum(wts[o]); c_ /= c_[-1]
        return [round(float(v_[min(len(v_) - 1, np.searchsorted(c_, q))]), 1) for q in qs]
    col = sample(rgb, F["uv"].mean(1))
    role_f = classify(col, F["cen"], F["nrm"])
    R["uv_density"] = {"all": dict(zip(["min", "p05", "median", "p95", "max"], [round(float(dens.min()), 1)] + wq(dens, w, [0.05, 0.5, 0.95]) + [round(float(dens.max()), 1)])),
                       "zero_uv_area_tris": int((F["uva"] < 1e-12).sum())}
    rf = role_f[ok]
    for n_ in ROLE_NAMES:
        m = rf == RI[n_]
        if m.sum() > 50:
            R["uv_density"][n_] = dict(zip(["p05", "median", "p95"], wq(dens[m], w[m], [0.05, 0.5, 0.95])))
    nz = F["nrm"][ok, 2]; nx = np.abs(F["nrm"][ok, 0]); ny = F["nrm"][ok, 1]
    for nm, m in {"上を向く面": nz > 0.7, "横を向く面": nx > 0.7, "前を向く面": ny > 0.7, "後ろを向く面": ny < -0.7}.items():
        R["uv_density"][nm] = dict(zip(["p05", "median", "p95"], wq(dens[m], w[m], [0.05, 0.5, 0.95])))
    # 絵の中の UV の使い方（覆っている画素の割合）
    L.log("UV の 1m あたりのドット：", R["uv_density"]["all"])
    # ---- 役割ごとの面積と色
    R["roles_area_m2"] = {n_: round(float(F["area"][role_f == RI[n_]].sum()), 3) for n_ in ROLE_NAMES if (role_f == RI[n_]).any()}
    # ---- 絵に入った光と影：塗装の面の明るさを、面の向きと高さで比べる
    lum = luma(col)
    pm = (role_f == RI["Paint"]) & ok
    def stats(m):
        if m.sum() < 20:
            return None
        v_ = lum[m]; a_ = F["area"][m]
        return {"area_m2": round(float(a_.sum()), 3), "p05": round(float(np.percentile(v_, 5)), 3),
                "median": round(float(np.median(v_)), 3), "p95": round(float(np.percentile(v_, 95)), 3)}
    nzA = F["nrm"][:, 2]; nxA = np.abs(F["nrm"][:, 0]); nyA = F["nrm"][:, 1]; zA = F["cen"][:, 2]
    R["paint_luma"] = {"全体": stats(pm), "上を向く面": stats(pm & (nzA > 0.7)), "横を向く面": stats(pm & (nxA > 0.7)),
                       "前を向く面": stats(pm & (nyA > 0.7)), "後ろを向く面": stats(pm & (nyA < -0.7)),
                       "下へ向く面": stats(pm & (nzA < -0.3))}
    # 横の面の高さごと（5cm おき）：明るい帯・暗い帯の高さ
    prof = []
    side = pm & (nxA > 0.7)
    for z0 in np.arange(0.15, 1.20, 0.05):
        m = side & (zA >= z0) & (zA < z0 + 0.05)
        if m.sum() >= 20:
            prof.append([round(float(z0), 2), int(m.sum()), round(float(np.median(lum[m])), 3), round(float(np.percentile(lum[m], 95)), 3)])
    R["paint_side_luma_by_height"] = prof
    # 上の面（ボンネット・屋根・トランク）：前後 20cm おき
    prof2 = []
    top = pm & (nzA > 0.7)
    for y0 in np.arange(-2.4, 2.4, 0.2):
        m = top & (F["cen"][:, 1] >= y0) & (F["cen"][:, 1] < y0 + 0.2)
        if m.sum() >= 20:
            prof2.append([round(float(y0), 1), int(m.sum()), round(float(np.median(lum[m])), 3), round(float(np.percentile(lum[m], 95)), 3)])
    R["paint_top_luma_by_y"] = prof2
    # 白く飛んだ所（塗装の中で、塗装の明るさの中央値の 1.8倍を超える面）
    med = float(np.median(lum[pm]))
    hot = pm & (lum > med * 1.8)
    R["paint_hot"] = {"threshold": round(med * 1.8, 3), "area_m2": round(float(F["area"][hot].sum()), 3),
                      "area_pct": round(float(F["area"][hot].sum() / max(1e-9, F["area"][pm].sum()) * 100), 1),
                      "where": cells(F["cen"][hot], F["area"][hot])}
    dk = pm & (lum < med * 0.55)
    R["paint_dark"] = {"threshold": round(med * 0.55, 3), "area_m2": round(float(F["area"][dk].sum()), 3),
                       "area_pct": round(float(F["area"][dk].sum() / max(1e-9, F["area"][pm].sum()) * 100), 1),
                       "where": cells(F["cen"][dk], F["area"][dk])}
    gm = role_f == RI["Glass"]
    R["glass_luma"] = stats(gm)
    L.log("塗装の明るさ：", R["paint_luma"]["全体"], "白く飛んだ所", R["paint_hot"]["area_pct"], "%、濃い影", R["paint_dark"]["area_pct"], "%")
    # ---- 材質の枠（役割ごと）
    me.materials.clear()
    for n_ in ROLE_NAMES:
        me.materials.append(L.ensure_material(n_))
    mi = role_f.astype(np.int64)
    me.polygons.foreach_set("material_index", mi)
    me.update()
    R["role_tris"] = {n_: int((role_f == RI[n_]).sum()) for n_ in ROLE_NAMES if (role_f == RI[n_]).any()}
    # ---- 色の絵を PNG で書き出す（大きさは元のまま。Unity では Point）
    texdir = A.get("texdir")
    if texdir:
        os.makedirs(texdir, exist_ok=True)
        L.save_png(os.path.join(texdir, NAME + ".png"), rgb)
    # ---- 確かめの画像（色の絵そのまま）
    if STAGEDIR:
        os.makedirs(STAGEDIR, exist_ok=True)
        for m in me.materials:
            nt = m.node_tree; nt.nodes.clear()
            out = nt.nodes.new("ShaderNodeOutputMaterial"); tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = base
            bs = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(tex.outputs[0], bs.inputs[0]); nt.links.new(bs.outputs[0], out.inputs[0]); nt.nodes.active = tex
        render_views([ob], os.path.join(STAGEDIR, NAME + "_views.png"), VIEWS_CAR)
        # 役割の色分け
        pal = np.array([[0.15, 0.35, 0.9], [0.1, 0.9, 0.9], [0.2, 0.2, 0.2], [1, 0.2, 0.2], [0.5, 0.3, 0.1], [0.05, 0.05, 0.05], [0.4, 0.4, 0.4], [0.9, 0.9, 0.2], [0.9, 0.5, 0.9], [0.2, 0.8, 0.2]], dtype=np.float32)
        for i, m in enumerate(me.materials):
            nt = m.node_tree; nt.nodes.clear()
            out = nt.nodes.new("ShaderNodeOutputMaterial"); bs = nt.nodes.new("ShaderNodeBsdfDiffuse"); bs.inputs[0].default_value = (*pal[i], 1)
            nt.links.new(bs.outputs[0], out.inputs[0]); m.diffuse_color = (*pal[i], 1)
        bpy.context.scene.display.shading.color_type = 'MATERIAL'
        render_views([ob], os.path.join(STAGEDIR, NAME + "_roles.png"), VIEWS_CAR)
    if "fbx" in A:
        L.export_fbx(A["fbx"], [ob])
        R["fbx"] = os.path.basename(A["fbx"])
    R["seconds"] = round(time.time() - t0, 1)
    L.write_json(A["report"], R)
    L.log("終わり %.1f 秒" % R["seconds"])


def cells(p, a, size=0.3, top=8):
    """面積の多い所（30cm の格子。左右は |x|）。"""
    d = {}
    for q, w_ in zip(p, a):
        k = (round(abs(q[0]) / size) * size, round(q[1] / size) * size, round(q[2] / size) * size)
        d[k] = d.get(k, 0.0) + w_
    tot = sum(d.values()) or 1.0
    return [{"abs_x": round(k[0], 1), "y": round(k[1], 1), "z": round(k[2], 1), "pct": round(v / tot * 100, 1)} for k, v in sorted(d.items(), key=lambda kv: -kv[1])[:top]]


# ======================================================================== 塊B
TRIS = int(A.get("tris", "14000"))
SS = int(A.get("ss", "4"))          # 焼くときの細かさ（1ドットを SS×SS で焼いて、平均する）

# 役割の組（★色の数は、車の4枚比べの B と同じ。灯りは赤と白で組を分ける〔尾灯の赤が灰色・白にまとまらないように〕）
# contrast：絵に入った明暗を弱める割合（1＝そのまま）。step：段にする明るさの幅（sRGB の値）。blur：まとめる前にならす回数（3×3）
PGROUPS = [
    dict(name="塗装", roles=["Paint"], k=4, contrast=0.25, step=0.050, blur=4, hi=1.10),   # k は 4（縁の線の明るい色・暗い色を足して 6 まで）
    dict(name="窓", roles=["Glass"], k=4, contrast=0.25, step=0.020, blur=3, hi=1.10),
    dict(name="黒い樹脂", roles=["Trim", "Bumper", "Under"], k=4, contrast=0.50, step=0.025, blur=3, hi=1.25),
    dict(name="タイヤ", roles=["Wheel"], k=3, contrast=0.50, step=0.025, blur=2, hi=1.25),
    dict(name="灯り（赤）", roles=["Light"], red=True, k=3, contrast=0.35, step=0.060, blur=4, hi=1.15),
    dict(name="灯り（白）", roles=["Light"], red=False, k=3, contrast=0.50, step=0.060, blur=2, hi=1.10),
    dict(name="金属（ホイール・めっき）", roles=["Chrome", "Rim", "Brake"], k=4, contrast=0.70, step=0.050, blur=1, hi=1.15),
]


def topo_check(o):
    bm = bmesh.new(); bm.from_mesh(o.data)
    open_e = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    nonman = sum(1 for e in bm.edges if len(e.link_faces) > 2)
    areas = np.array([f.calc_area() for f in bm.faces])
    comp = [-1] * len(bm.verts); bm.verts.ensure_lookup_table(); nc = 0
    for v in bm.verts:
        if comp[v.index] >= 0:
            continue
        stack = [v]; comp[v.index] = nc
        while stack:
            x = stack.pop()
            for e in x.link_edges:
                w_ = e.other_vert(x)
                if comp[w_.index] < 0:
                    comp[w_.index] = nc; stack.append(w_)
        nc += 1
    res = {"tris": len(bm.faces), "verts": len(bm.verts), "open_edges": open_e, "nonmanifold_edges": nonman,
           "zero_area_tris": int((areas < 1e-12).sum()), "components": nc}
    bm.free()
    return res


def smooth_face_classes(ob, iters):
    """面の組（pcl_lib.classify_normal：R L F B T D）を、面とそのとなり（辺でつながる面）の面積の多数決で iters 回ならし、面の属性 uvc（1〜6）に書く。"""
    me = ob.data
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    codes = L.CLASS_CODES
    cls = np.array([codes.index(L.classify_normal(f.normal)) for f in bm.faces])
    area = np.array([f.calc_area() for f in bm.faces])
    nbrs = [[e.link_faces[1].index if e.link_faces[0] == f else e.link_faces[0].index for e in f.edges if len(e.link_faces) == 2] for f in bm.faces]
    first = cls.copy()
    for _ in range(iters):
        new = cls.copy()
        for i, nb in enumerate(nbrs):
            votes = {}
            for j in [i] + nb:
                votes[cls[j]] = votes.get(cls[j], 0.0) + area[j]
            new[i] = max(votes.items(), key=lambda kv: kv[1])[0]
        cls = new
    lay = bm.faces.layers.int.get("uvc") or bm.faces.layers.int.new("uvc")
    for f in bm.faces:
        f[lay] = int(cls[f.index]) + 1
    bm.to_mesh(me); bm.free()
    return int((cls != first).sum())


def _uv_get(ob):
    a = np.zeros(len(ob.data.loops) * 2); ob.data.uv_layers.active.data.foreach_get("uv", a)
    return a.reshape(-1, 3, 2)


def _uv_set(ob, U):
    ob.data.uv_layers.active.data.foreach_set("uv", U.reshape(-1)); ob.data.update()


def _island_lists(ob):
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.faces.ensure_lookup_table()
    isl = [np.array([f.index for f in fs]) for fs in L._islands(bm)]
    bm.free()
    return isl


def _spread(U, area, faces):
    """島の中で、1m あたりのドットが島の平均から ±10% を外れる面積の割合（裏返った面・壊れた値は 1 を足す）。"""
    u = U[faces]
    s = 0.5 * ((u[:, 1, 0] - u[:, 0, 0]) * (u[:, 2, 1] - u[:, 0, 1]) - (u[:, 2, 0] - u[:, 0, 0]) * (u[:, 1, 1] - u[:, 0, 1]))
    a = area[faces]
    if not np.all(np.isfinite(s)) or np.abs(s).sum() < 1e-12:
        return 9.0
    sg = 1.0 if s.sum() >= 0 else -1.0
    flipped = int(((s * sg) <= 0).sum())
    r = np.sqrt(np.abs(s) / np.maximum(a, 1e-12)); rbar = math.sqrt(np.abs(s).sum() / max(a.sum(), 1e-12))
    dev = np.abs(r / rbar - 1.0)
    return float(a[dev > 0.10].sum() / max(a.sum(), 1e-12)) + flipped


def _split(ob, targets):
    """島を、3D の長い向き（主成分）の中央で2つに切る（切り口の辺に seam）。"""
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.faces.ensure_lookup_table()
    side = {}
    for faces in targets:
        P = np.array([tuple(bm.faces[i].calc_center_median()) for i in faces]); a = np.array([bm.faces[i].calc_area() for i in faces])
        c = (P * a[:, None]).sum(0) / a.sum(); X = P - c
        ev, evec = np.linalg.eigh((X * a[:, None]).T @ X)
        t = X @ evec[:, -1]; med = float(np.median(t))
        for i, ti in zip(faces, t):
            side[int(i)] = ti > med
    n = 0
    for e in bm.edges:
        if len(e.link_faces) == 2:
            fa, fb = e.link_faces
            if fa.index in side and fb.index in side and side[fa.index] != side[fb.index] and not e.seam:
                e.seam = True; n += 1
    bm.to_mesh(ob.data); bm.free()
    return n


def unwrap_even(ob, rounds, lim):
    """★展開をそろえる：島ごとに、CONFORMAL と MINIMUM_STRETCH の両方で開き、±10% を外れる面積の少ないほうを使う。
    それでも外れる面積が lim を超える島は、長い向きの中央で2つに切って、開き直す（rounds 回まで）。"""
    area = face_arrays_area(ob)
    log = []
    for rnd in range(rounds + 1):
        L.unwrap([ob], method='CONFORMAL'); U1 = _uv_get(ob)
        L.unwrap([ob], method='MINIMUM_STRETCH'); U2 = _uv_get(ob)
        isl = _island_lists(ob)
        U = U1.copy(); bad = []; n2 = 0; tot_bad = 0.0
        for faces in isl:
            s1 = _spread(U1, area, faces); s2 = _spread(U2, area, faces)
            s = s1
            if s2 < s1:
                U[faces] = U2[faces]; s = s2; n2 += 1
            if s > lim and len(faces) >= 6:
                bad.append(faces); tot_bad += area[faces].sum()
        _uv_set(ob, U)
        log.append({"round": rnd, "islands": len(isl), "min_stretch_used": n2, "over_lim_islands": len(bad), "over_lim_area_m2": round(float(tot_bad), 3)})
        L.log("展開 %d 回目：島 %d（MINIMUM_STRETCH %d）、外れの多い島 %d（%.2f ㎡）" % (rnd, len(isl), n2, len(bad), tot_bad))
        if rnd == rounds or not bad:
            break
        _split(ob, bad)
    return log


def face_arrays_area(ob):
    me = ob.data; nf = len(me.polygons)
    tri = np.zeros(nf * 3, dtype=np.int64); me.polygons.foreach_get("vertices", tri); tri = tri.reshape(nf, 3)
    co = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    P = co[tri]
    return 0.5 * np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1)


def masked_blur(a, m, it):
    """m の中だけで、3×3 の平均を it 回（m の外の値は使わない）。"""
    if it <= 0:
        return a.copy()
    w0 = m.astype(np.float32)
    x = np.where(m[..., None], a, 0.0)
    for _ in range(it):
        acc = x.copy(); w_ = w0.copy()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            acc += np.roll(np.roll(x, dy, 0), dx, 1); w_ += np.roll(np.roll(w0, dy, 0), dx, 1)
        x = np.where(m[..., None], acc / np.maximum(w_, 1e-6)[..., None], 0.0)
    return np.where(m[..., None], x, a)


def kmeans(x, k, it=15):
    """明るさの分位から始める k平均（車の4枚比べの B と同じ）。"""
    lum = luma(x)
    order = np.argsort(lum)
    cen = x[order[np.linspace(0, len(x) - 1, k).astype(int)]].copy()
    for _ in range(it):
        d = ((x[:, None, :] - cen[None, :, :]) ** 2).sum(-1)
        lab = d.argmin(1)
        for j in range(k):
            mm = lab == j
            if mm.any():
                cen[j] = x[mm].mean(0)
    # 使われない中心・同じ中心を除く
    used = sorted(set(lab.tolist()))
    remap = {o: i for i, o in enumerate(used)}
    return np.array([remap[v] for v in lab]), cen[used]


NB4 = ((1, 0), (-1, 0), (0, 1), (0, -1))


def clean_isolated(lab, grp, H, W):
    """まわり（上下左右）に同じ色がない1画素を、同じ組の となりに いちばん多い色にする（偶数と奇数の画素を順に。市松模様が残らないように）。"""
    yy, xx = np.mgrid[0:H, 0:W]
    changed = 0
    for parity in (0, 1, 0, 1, 0, 1):
        nb = [np.roll(lab, s, a) for (s, a) in NB4]
        ng = [np.roll(grp, s, a) for (s, a) in NB4]
        same = np.zeros((H, W), dtype=bool)
        for n_ in nb:
            same |= n_ == lab
        cand = (lab >= 0) & ~same & (((yy + xx) % 2) == parity)
        best = lab.copy(); bestc = np.zeros((H, W), dtype=np.int32)
        for i in range(4):
            c = np.zeros((H, W), dtype=np.int32)
            for j in range(4):
                c += ((nb[j] == nb[i]) & (ng[j] == grp)).astype(np.int32)
            ok = (ng[i] == grp) & (nb[i] >= 0) & (c > bestc)
            best = np.where(ok, nb[i], best); bestc = np.where(ok, c, bestc)
        upd = cand & (bestc > 0)
        changed += int(upd.sum())
        lab = np.where(upd, best, lab)
    return lab, changed


def small_components(lab, grp, maxn):
    """同じ色のつながり（上下左右）が maxn 画素以下の物を、となりの（同じ組の）いちばん多い色にする。"""
    H, W = lab.shape
    seen = np.zeros((H, W), dtype=bool)
    out = lab.copy(); n_fixed = 0
    for y0 in range(H):
        for x0 in range(W):
            if seen[y0, x0] or lab[y0, x0] < 0:
                continue
            v = lab[y0, x0]; comp = [(y0, x0)]; seen[y0, x0] = True; i = 0
            while i < len(comp) and len(comp) <= maxn:
                y, x = comp[i]; i += 1
                for dy, dx in NB4:
                    yy_, xx_ = y + dy, x + dx
                    if 0 <= yy_ < H and 0 <= xx_ < W and not seen[yy_, xx_] and lab[yy_, xx_] == v:
                        seen[yy_, xx_] = True; comp.append((yy_, xx_))
            if len(comp) > maxn:
                # 大きいまとまり：残りも見た印を付ける
                while i < len(comp):
                    y, x = comp[i]; i += 1
                    for dy, dx in NB4:
                        yy_, xx_ = y + dy, x + dx
                        if 0 <= yy_ < H and 0 <= xx_ < W and not seen[yy_, xx_] and lab[yy_, xx_] == v:
                            seen[yy_, xx_] = True; comp.append((yy_, xx_))
                continue
            cnt = {}
            g = grp[y0, x0]
            for (y, x) in comp:
                for dy, dx in NB4:
                    yy_, xx_ = y + dy, x + dx
                    if 0 <= yy_ < H and 0 <= xx_ < W and lab[yy_, xx_] >= 0 and lab[yy_, xx_] != v and grp[yy_, xx_] == g:
                        cnt[lab[yy_, xx_]] = cnt.get(lab[yy_, xx_], 0) + 1
            if cnt:
                nv_ = max(cnt.items(), key=lambda kv: kv[1])[0]
                for (y, x) in comp:
                    out[y, x] = nv_
                n_fixed += 1
    return out, n_fixed


def stage_b():
    ob, base = import_glb()
    # ---------------- 軽い形（前回の軽い版と同じ作り：UV なしで Decimate。UV の継ぎ目に引っぱられないように）
    lite = ob.copy(); lite.data = ob.data.copy(); lite.name = "AI_Pix"; lite.data.name = "AI_Pix"
    bpy.context.scene.collection.objects.link(lite)
    while lite.data.uv_layers:
        lite.data.uv_layers.remove(lite.data.uv_layers[0])
    lite.data.materials.clear()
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
    L.triangulate(lite); L.smooth_by_angle(lite, SMOOTH); lite.data.update()
    R["decimate_ratio"] = round(ratio, 6)
    R["check_lite"] = topo_check(lite)
    L.log("軽い形：", R["check_lite"])
    # ---------------- 展開（今の車と同じ：面の組と折れ目 50° で島を切り、島ごとに 1m＝64ドット、格子を車の向きにそろえて並べる）
    lite.data.materials.append(L.ensure_material("Bake"))
    # ★面の組（右・左・前・後ろ・上・下）を、となりの面との多数決で3回ならす（軽い形の三角形は向きがばらつき、組の境がぎざぎざになって、小さな島が多くできたため）
    R["face_class_changed"] = smooth_face_classes(lite, CL_UV["class_smooth"])
    L.mark_seams(lite, CL_UV["seam_deg"])
    R["uv_rounds"] = unwrap_even(lite, CL_UV["rounds"], CL_UV["spread"])
    W, H, uvrec = L.layout_uv([lite], 64)
    R["uv"] = {k: (round(v, 4) if isinstance(v, float) else v) for k, v in uvrec.items()}
    L.log("展開：%d×%d、島 %d、密度 平均 %.3f（5%% %.3f、95%% %.3f）" % (W, H, uvrec["islands"], uvrec.get("density_mean", 0), uvrec.get("density_p05", 0), uvrec.get("density_p95", 0)))
    # 三角形ごとの 1m あたりのドット（面積で重みを付けた分位、±10% を外れる面積の割合）
    F = face_arrays(lite)
    ok = F["area"] > 1e-8
    dens = np.sqrt(F["uva"][ok] * W * H / F["area"][ok]); w8 = F["area"][ok]
    o_ = np.argsort(dens); c_ = np.cumsum(w8[o_]); c_ /= c_[-1]
    q = lambda p: round(float(dens[o_][min(len(o_) - 1, np.searchsorted(c_, p))]), 1)
    R["uv_density_dots_per_m"] = {"min": round(float(dens.min()), 1), "p05": q(0.05), "median": q(0.5), "p95": q(0.95), "max": round(float(dens.max()), 1),
                                  "outside_10pct_area_pct": round(float(w8[np.abs(dens - 64) > 6.4].sum() / w8.sum() * 100), 2)}
    L.log("1m あたりのドット：", R["uv_density_dots_per_m"])

    # ---------------- 焼く（元の形の色 → 軽い形の新しい展開。SS×SS で焼いて平均）
    t1 = time.time()
    W4, H4 = W * SS, H * SS
    base.colorspace_settings.name = 'Non-Color'   # 色の値をそのまま運ぶ（sRGB の値のまま）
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
    _n = L.image_array(img_nrm); nrm, _ = L.dilate_fill(_n[..., :3], _n[..., 3] > 0.5, steps=3)   # ★島の縁のドット（中心が三角形の外で、焼けていない）は、となりの値で埋める
    nrm = nrm / np.maximum(1e-6, np.linalg.norm(nrm, axis=2, keepdims=True))
    lite.data.materials[0]["pcl_bevel"] = 0.02
    img_edge = L.new_image("edge", W, H); L.bake_pass([lite], img_edge, "EDGE", samples=16, hide=[ob])
    ed = L.image_array(img_edge); ed2, _ = L.dilate_fill(ed[..., :2], ed[..., 3] > 0.5, steps=3)   # 縁のドットを、焼けていない値（0）のまま使うと、島の縁を一周する線になった
    edge = np.clip(1.0 - ed2[..., 0], 0, 1); pointy = ed2[..., 1]
    R["bake_s"] = round(time.time() - t1, 1)
    L.log("焼いた：%.1f 秒（%d×%d）" % (R["bake_s"], W4, H4))

    # ---------------- 役割（細かい焼きの点ごとに決め、ドットごとに多数決。色は、多い役割の点だけの平均）
    rgb4 = col4[..., :3]
    role4 = classify(rgb4, pos4, None)
    role4 = np.where(cov4, role4, -1)
    cnt = np.zeros((H, W, len(ROLE_NAMES)), dtype=np.int32)
    r4 = role4.reshape(H, SS, W, SS)
    for i in range(len(ROLE_NAMES)):
        cnt[..., i] = (r4 == i).sum((1, 3))
    ncov = cnt.sum(-1)
    cov = ncov > 0
    role = np.where(cov, cnt.argmax(-1), -1)
    sel = (role4.reshape(H, SS, W, SS) == role[:, None, :, None])
    c4 = rgb4.reshape(H, SS, W, SS, 3)
    col = (c4 * sel[..., None]).sum((1, 3)) / np.maximum(sel.sum((1, 3)), 1)[..., None]
    pos = (pos4.reshape(H, SS, W, SS, 3) * cov4.reshape(H, SS, W, SS)[..., None]).sum((1, 3)) / np.maximum(ncov, 1)[..., None]
    raw = col.copy()
    # 役割の 1画素のかけらを、となりの役割へ（同じ役割が上下左右に1つもない画素）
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
    # ★直し2回目：役割の境のぎざぎざ（境のにじみ・はみ出した点）をならす。となり 8つのうち 5つ以上が、ほかの1つの役割なら、その役割にする（2回）
    n_sm = 0
    if A.get("role_smooth", "1") == "1":
        D8 = ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1))
        for _ in range(2):
            nb8 = np.stack([np.roll(np.roll(role, dy, 0), dx, 1) for dy, dx in D8])
            cnt8 = np.stack([(nb8 == i).sum(0) for i in range(len(ROLE_NAMES))])
            top = cnt8.argmax(0); topn = cnt8.max(0)
            ch = cov & (topn >= 5) & (top != role)
            n_sm += int(ch.sum())
            role = np.where(ch, top, role)
            # 役割を変えた点の色は、新しい役割の となりの点の色の平均にする（元の役割の色が残って点にならないように）
            acc = np.zeros_like(col); nn = np.zeros(role.shape, dtype=np.float32)
            for dy, dx in D8:
                rr_ = np.roll(np.roll(role, dy, 0), dx, 1); cc_ = np.roll(np.roll(col, dy, 0), dx, 1)
                okn = (rr_ == role) & ~np.roll(np.roll(ch, dy, 0), dx, 1)
                acc += cc_ * okn[..., None]; nn += okn
            col = np.where((ch & (nn > 0))[..., None], acc / np.maximum(nn, 1)[..., None], col)
    R["role_smooth_px"] = n_sm
    R["role_px"] = {n_: int((role == RI[n_]).sum()) for n_ in ROLE_NAMES if (role == RI[n_]).any()}
    L.log("役割（ドット）：", R["role_px"])

    # ---------------- ナンバーの板（後ろの中央の、黒い樹脂の四角）：1色の板にする
    plate = cov & np.isin(role, [RI["Trim"]]) & (pos[..., 1] < -2.0) & (np.abs(pos[..., 0]) < 0.45) & (pos[..., 2] > 0.62) & (pos[..., 2] < 0.95) & (nrm[..., 1] < -0.5)
    if plate.any():
        pp = pos[plate]
        R["plate"] = {"px": int(plate.sum()), "x": [round(float(pp[:, 0].min()), 3), round(float(pp[:, 0].max()), 3)],
                      "z": [round(float(pp[:, 2].min()), 3), round(float(pp[:, 2].max()), 3)], "y": [round(float(pp[:, 1].min()), 3), round(float(pp[:, 1].max()), 3)]}
        L.log("ナンバーの板：", R["plate"])

    # ---------------- 組ごとに：ならす → 明暗を弱める → 段にする → k平均 → 1画素のかけらを除く
    h_, s_, v_ = hsv(col)
    redish = ((h_ < 30) | (h_ > 330)) & (s_ > 0.35)
    grp = np.full((H, W), -1, dtype=np.int32)
    for gi, g in enumerate(PGROUPS):
        m = cov & np.isin(role, [RI[n_] for n_ in g["roles"]])
        if "red" in g:
            m &= (redish if g["red"] else ~redish)
        grp[m & (grp < 0)] = gi
    work = col.copy()
    pal = []; lab = np.full((H, W), -1, dtype=np.int32); R["groups"] = []
    for gi, g in enumerate(PGROUPS):
        m = grp == gi
        if g["name"].startswith("黒い樹脂"):
            m_np = m & ~plate
        else:
            m_np = m
        if not m.any():
            continue
        cb = masked_blur(work, m, g["blur"])
        Lb = np.maximum(luma(cb), 1e-4)
        Lref = float(np.median(Lb[m]))
        Lc = Lref + (Lb - Lref) * g["contrast"]
        Lc = np.minimum(Lc, Lref * g["hi"])
        Ls = np.maximum(np.round(Lc / g["step"]) * g["step"], g["step"] * 0.5)
        # ★色み（明るさで割った色）は、組の中央値1つにそろえる（色みの細かい揺れを k平均が分けて、まだらになったため）。明るさの段だけが残る
        chroma = np.median(cb[m] / Lb[m][:, None], axis=0)
        c2 = np.clip(chroma[None, None, :] * Ls[..., None], 0, 1)
        x = c2[m_np].astype(np.float32)
        if len(x) == 0:
            continue
        uniq = len(np.unique(np.round(x * 255).astype(np.int32), axis=0))
        l_, cen = kmeans(x, min(g["k"], uniq))
        lab[m_np] = len(pal) + l_
        start = len(pal); pal.extend(list(cen))
        if g["name"].startswith("黒い樹脂") and plate.any():
            # ナンバーの板：板の色の中央値に近い、組の色 1つ
            med = np.median(c2[plate], axis=0)
            j = int(np.argmin(((cen - med) ** 2).sum(-1)))
            lab[plate] = start + j
        R["groups"].append({"name": g["name"], "px": int(m.sum()), "Lref": round(Lref, 3), "colors": len(cen),
                            "palette": ["#%02X%02X%02X" % tuple(int(round(c * 255)) for c in cc) for cc in cen]})
    pal = np.array(pal, dtype=np.float32)
    # 縁の線（★今の車と同じ作り：焼いた面の折れ（Bevel の法線と面の法線の差）と出っ張り（pointiness）。
    # はっきり出っ張った角だけ明るい色に、はっきりへこんだ角だけ暗い色に。塗装だけ。一周させない）
    convex = (pointy > CL_EDGE["convex_p"]) & (edge > CL_EDGE["edge"])
    concave = (pointy < CL_EDGE["concave_p"]) & (edge > CL_EDGE["edge"])
    # 塗装のいちばん多い色の、明るい色（×hi）と暗い色（×lo）を、縁の線の色として足す（塗装の色の数は 6 まで）
    pm = grp == 0
    paint_ids, paint_n = np.unique(lab[pm & (lab >= 0)], return_counts=True)
    main = pal[int(paint_ids[np.argmax(paint_n)])]
    extra = [len(pal), len(pal) + 1]
    pal = np.concatenate([pal, np.clip(np.array([main * CL_EDGE["hi"], main * CL_EDGE["lo"]], dtype=np.float32), 0, 1)])
    n_cv = int((pm & convex & (lab >= 0)).sum()); n_cc = int((pm & concave & ~convex & (lab >= 0)).sum())
    lab = np.where(pm & convex & (lab >= 0), extra[0], lab)
    lab = np.where(pm & concave & ~convex & (lab >= 0), extra[1], lab)
    R["edge_lines_px"] = {"明るい（出っ張った角）": n_cv, "暗い（へこんだ角）": n_cc,
                          "colors": ["#%02X%02X%02X" % tuple(int(round(c * 255)) for c in pal[e_]) for e_ in extra]}
    lab, n_iso = clean_isolated(lab, grp, H, W)
    # 小さなまとまり（3画素以下）は、塗装と尾灯の赤だけ（エンブレム・尾灯の中の文字のような模様。ほかの組の小さな部品は残す）
    only = np.where(np.isin(grp, SMALL_GROUPS), grp, -1)
    lab_s, n_small = small_components(np.where(only >= 0, lab, -1), only, 3)
    lab = np.where(only >= 0, lab_s, lab)
    lab, n_iso2 = clean_isolated(lab, grp, H, W)
    R["cleanup"] = {"isolated_px": n_iso + n_iso2, "small_components": n_small}
    res = np.zeros((H, W, 3), dtype=np.float32)
    res[lab >= 0] = pal[lab[lab >= 0]]
    covf = lab >= 0
    R["colors_used"] = {g["name"]: int(len(np.unique(lab[(grp == gi) & covf]))) for gi, g in enumerate(PGROUPS) if ((grp == gi) & covf).any()}
    R["colors_total"] = int(len(np.unique(lab[covf])))
    L.log("色の数：", R["colors_used"], "合わせて", R["colors_total"], "、片付け", R["cleanup"], "縁の線", R["edge_lines_px"])
    # 島の外：となりの色で埋める（Point とミップマップで、島の外の色がにじまないように）
    fill, _ = L.dilate_fill(res, covf, steps=6)
    texdir = A["texdir"]; os.makedirs(texdir, exist_ok=True)
    L.save_png(os.path.join(texdir, NAME + ".png"), fill)
    R["texture"] = {"file": NAME + ".png", "size": [W, H]}
    if STAGEDIR:
        os.makedirs(STAGEDIR, exist_ok=True)
        rawf, _ = L.dilate_fill(raw, cov, steps=6)
        L.save_png(os.path.join(STAGEDIR, NAME + "_1_baked.png"), rawf)
        pc = np.array([[0.15, 0.35, 0.9], [0.1, 0.9, 0.9], [0.2, 0.2, 0.2], [1, 0.2, 0.2], [0.5, 0.3, 0.1], [0.05, 0.05, 0.05], [0.4, 0.4, 0.4], [0.9, 0.9, 0.2], [0.9, 0.5, 0.9], [0.2, 0.8, 0.2]], dtype=np.float32)
        rm = np.zeros((H, W, 3), dtype=np.float32); rm[cov] = pc[role[cov]]
        rm[plate] = (1, 1, 1)
        rm[pm & convex] = (1, 1, 0.6); rm[pm & concave] = (1, 0, 1)
        L.save_png(os.path.join(STAGEDIR, NAME + "_2_roles.png"), rm)
        L.save_png(os.path.join(STAGEDIR, NAME + "_3_final.png"), fill)

    # ---------------- 材質の枠：面ごとに、UV の中心のドットの役割
    me = lite.data
    F = face_arrays(lite)
    uvc = F["uv"].mean(1)
    fx = np.clip((uvc[:, 0] * W).astype(int), 0, W - 1); fy = np.clip((uvc[:, 1] * H).astype(int), 0, H - 1)
    frole = role[fy, fx]
    # 中心が島の外（細い三角形）なら、3つの角の役割の多数決
    bad = frole < 0
    if bad.any():
        for i in np.where(bad)[0]:
            rs = [role[np.clip(int(F["uv"][i, k, 1] * H), 0, H - 1), np.clip(int(F["uv"][i, k, 0] * W), 0, W - 1)] for k in range(3)]
            rs = [r_ for r_ in rs if r_ >= 0]
            frole[i] = max(set(rs), key=rs.count) if rs else RI["Paint"]
    me.materials.clear()
    for n_ in ROLE_NAMES:
        me.materials.append(L.ensure_material(n_))
    me.polygons.foreach_set("material_index", frole.astype(np.int64))
    me.update()
    R["role_tris"] = {n_: int((frole == RI[n_]).sum()) for n_ in ROLE_NAMES if (frole == RI[n_]).any()}
    if STAGEDIR:
        for m in me.materials:
            nt = m.node_tree; nt.nodes.clear()
            o3 = nt.nodes.new("ShaderNodeOutputMaterial"); t3 = nt.nodes.new("ShaderNodeTexImage")
            t3.image = bpy.data.images.load(os.path.join(texdir, NAME + ".png")) if "pix_img" not in bpy.data.images else bpy.data.images["pix_img"]
            t3.image.name = "pix_img"; t3.interpolation = 'Closest'
            bs = nt.nodes.new("ShaderNodeBsdfDiffuse"); nt.links.new(t3.outputs[0], bs.inputs[0]); nt.links.new(bs.outputs[0], o3.inputs[0]); nt.nodes.active = t3
        ob.hide_render = True
        render_views([lite], os.path.join(STAGEDIR, NAME + "_views.png"), VIEWS_CAR)
    # ★直し1回目：法線を、元の形（細かい方。角度 36° で付けた法線）から写す（Data Transfer、いちばん近い面の補間）。
    # 軽い形の面の向きのばらつきで、窓に三角形の照り返し（白く飛ぶ所）と、フェンダーにまだらの影が出たため
    if A.get("normals_from_orig", "1") == "1":
        def corner_normals(m_):
            a_ = np.zeros(len(m_.loops) * 3); m_.corner_normals.foreach_get("vector", a_); return a_.reshape(-1, 3)
        own = corner_normals(me)
        md = lite.modifiers.new("nt", 'DATA_TRANSFER'); md.object = ob
        md.use_loop_data = True; md.data_types_loops = {'CUSTOM_NORMAL'}; md.loop_mapping = 'POLYINTERP_NEAREST'
        L.apply_modifiers(lite)
        me = lite.data
        got = corner_normals(me)
        pn = np.zeros(len(me.polygons) * 3); me.polygons.foreach_get("normal", pn); pn = np.repeat(pn.reshape(-1, 3), 3, axis=0)
        # 写した法線が面と逆を向く所（薄い所で、反対側の面から写った）は、軽い形の自分の法線に戻す
        badl = (got * pn).sum(1) < 0.2
        fixed = np.where(badl[:, None], own, got)
        me.normals_split_custom_set([tuple(v) for v in fixed])
        me.update()
        R["normals"] = {"how": "元の形から写した（DATA_TRANSFER、POLYINTERP_NEAREST）", "kept_own_corners": int(badl.sum()), "corners": int(len(badl))}
        L.log("法線：元の形から写した。面と逆を向いた角 %d / %d は、自分の法線に戻した" % (int(badl.sum()), len(badl)))
    if "fbx" in A:
        L.export_fbx(A["fbx"], [lite])
        R["fbx"] = os.path.basename(A["fbx"])
    R["seconds"] = round(time.time() - t0, 1)
    L.write_json(A["report"], R)
    L.log("終わり %.1f 秒" % R["seconds"])


CL_EDGE = {"edge": 0.12, "convex_p": 0.53, "concave_p": 0.44, "hi": 1.14, "lo": 0.80}
CL_UV = {"class_smooth": int(A.get("class_smooth", "3")), "seam_deg": float(A.get("seam_deg", "50")), "rounds": int(A.get("uv_rounds", "4")), "spread": float(A.get("uv_spread", "0.02"))}
SMALL_GROUPS = [0, 4]   # 塗装、灯り（赤）

if STAGE == "A":
    stage_a()
elif STAGE == "B":
    stage_b()
