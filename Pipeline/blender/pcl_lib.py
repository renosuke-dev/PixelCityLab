# -*- coding: utf-8 -*-
"""
PixelCityLab：Blender 側の共通の処理（2026-12-10 Blenderで車を作る試し 塊A）。
Blender 5.2 を画面なし（--background --factory-startup --python）で動かして使う。アドオンは足さない（標準の FBX 書き出しと Cycles だけ）。

座標（Blender の中）：X＝右、Y＝前、Z＝上。長さはメートル。原点＝車の中心の地面。
書き出し：FBX（Unity で 1m＝0.25、前＝+Z、上＝+Y になるように変換。塊A の箱で確かめる）。
絵：1m＝64ドット（車の決まり）。UV は、どの面でも 1m＝64ドットになるように、島ごとに大きさをそろえ、
    ドットの格子が車の前後・上下（上の面は左右・前後）にそろうように回してから並べる。
"""
import bpy, bmesh, math, json, os, sys, time
import numpy as np
from mathutils import Vector, Matrix

PX_PER_M = 64

# ---------------------------------------------------------------- 引数・場面
def parse_args():
    argv = sys.argv
    a = argv[argv.index("--") + 1:] if "--" in argv else []
    d = {}
    for i in range(0, len(a) - 1, 2):
        if a[i].startswith("--"):
            d[a[i][2:]] = a[i + 1]
    return d


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0
    return sc


def log(*a):
    print("[pcl]", *a, flush=True)


# ---------------------------------------------------------------- メッシュ
def mesh_object(name, bm, parent=None, location=(0, 0, 0), mats=None):
    """bmesh から物を作る。マテリアルの枠は、面の番号より先に入れる（枠が無いと、面のマテリアルの番号が0に丸められる。塊A で確かめた）。"""
    me = bpy.data.meshes.new(name)
    for n in (mats or []):
        me.materials.append(ensure_material(n))
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = location
    if parent is not None:
        ob.parent = parent
    return ob


def ensure_material(name, color=(0.8, 0.8, 0.8, 1.0)):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf is not None:
            bsdf.inputs["Base Color"].default_value = color
    return m


def set_materials(ob, names):
    ob.data.materials.clear()
    for n in names:
        ob.data.materials.append(ensure_material(n))


def apply_modifiers(ob):
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    for m in list(ob.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)


def triangulate(ob):
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method='BEAUTY', ngon_method='BEAUTY')
    bm.to_mesh(ob.data); bm.free()


def smooth_by_angle(ob, deg):
    me = ob.data
    me.shade_smooth()
    me.set_sharp_from_angle(angle=math.radians(deg))


# ---------------------------------------------------------------- UV：島ごとに 1m＝64ドット、格子を車の向きにそろえる
# 面の向きの組（外から見た絵の右＝u、上＝v）。どれも u×v＝外向きの法線になる（右手系）
AXES = {
    'R': ((0, 1, 0), (0, 0, 1)), 'L': ((0, -1, 0), (0, 0, 1)),
    'F': ((-1, 0, 0), (0, 0, 1)), 'B': ((1, 0, 0), (0, 0, 1)),
    'T': ((1, 0, 0), (0, 1, 0)), 'D': ((1, 0, 0), (0, -1, 0)),
}
CLASS_CODES = ['R', 'L', 'F', 'B', 'T', 'D', 'X']  # X：車輪の接地面（まわりの長さに沿って v）


def classify_normal(n):
    ax = max(range(3), key=lambda k: abs(n[k]))
    if ax == 0:
        return 'R' if n[0] > 0 else 'L'
    if ax == 1:
        return 'F' if n[1] > 0 else 'B'
    return 'T' if n[2] > 0 else 'D'


def face_class(f, layer):
    """面の組。面の属性 uvc（1〜7）があればそれ、無ければ法線から。"""
    if layer is not None:
        c = f[layer]
        if c > 0:
            return CLASS_CODES[c - 1]
    return classify_normal(f.normal)


def mark_seams(ob, angle_deg=50.0):
    """島の境目：面の組が変わる所、マテリアルが変わる所、折れ目（angle_deg 以上）、開いた辺。"""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    lay = bm.faces.layers.int.get("uvc")
    cls = {f.index: face_class(f, lay) for f in bm.faces}
    lim = math.radians(angle_deg)
    for e in bm.edges:
        lf = e.link_faces
        if len(lf) != 2:
            e.seam = True; continue
        a, b = lf
        e.seam = e.seam or (cls[a.index] != cls[b.index] or a.material_index != b.material_index or a.normal.angle(b.normal, 0.0) > lim)
    if lay is not None:
        # 接地面（X）は、輪を1か所だけ切る（y が最小の辺のうち1本）
        pass
    bm.to_mesh(ob.data); bm.free()


def unwrap(objs, method='CONFORMAL'):
    bpy.ops.object.mode_set(mode='OBJECT') if bpy.context.object and bpy.context.object.mode != 'OBJECT' else None
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for ob in objs:
        if not ob.data.uv_layers:
            ob.data.uv_layers.new(name="UVMap")
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.unwrap(method=method, fill_holes=True, correct_aspect=True, margin=0.0)
    bpy.ops.object.mode_set(mode='OBJECT')


def _islands(bm):
    """辺の seam を越えない、つながった面のまとまり。"""
    parent = list(range(len(bm.faces)))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]; a = parent[a]
        return a
    for e in bm.edges:
        if e.seam or len(e.link_faces) != 2:
            continue
        a, b = e.link_faces
        ra, rb = find(a.index), find(b.index)
        if ra != rb:
            parent[ra] = rb
    groups = {}
    for f in bm.faces:
        groups.setdefault(find(f.index), []).append(f)
    return list(groups.values())


def _tangent_frame(cls, center, normal, ob):
    if cls != 'X':
        au, av = AXES[cls]
        return Vector(au), Vector(av)
    # 車輪の接地面：u＝車軸（左右）、v＝まわりの向き
    ax = Vector((1, 0, 0))
    r = (center - Vector((center.x, 0, 0)))  # 車輪の中心は、その物の原点（ローカル）
    t = ax.cross(r).normalized()
    side = 1.0 if ob.get("pcl_side", 1) > 0 else -1.0
    return ax * side, t


def layout_uv(objs, px_per_m=PX_PER_M, pad=4, widths=(256, 512, 1024, 2048)):
    """島ごとに大きさ（1m＝px_per_m）と向きをそろえて、棚に並べる。返り値：(W, H, 島の数, 記録)。"""
    isl = []  # (ob, faces の index の一覧, 2D の点の配列（ドット）)
    rec = {"islands": 0, "mirrored": 0, "density_err_max": 0.0}
    per_obj = {}
    for ob in objs:
        bm = bmesh.new(); bm.from_mesh(ob.data)
        bm.faces.ensure_lookup_table()
        uvl = bm.loops.layers.uv.active
        lay = bm.faces.layers.int.get("uvc")
        for faces in _islands(bm):
            a3 = sum(f.calc_area() for f in faces)
            auv = 0.0
            P, T = [], []
            for f in faces:
                uvs = [l[uvl].uv.copy() for l in f.loops]
                s = 0.0
                for i in range(len(uvs)):
                    j = (i + 1) % len(uvs)
                    s += uvs[i].x * uvs[j].y - uvs[j].x * uvs[i].y
                auv += abs(s) * 0.5
                cls = face_class(f, lay)
                au, av = _tangent_frame(cls, f.calc_center_median(), f.normal, ob)
                for i, l in enumerate(f.loops):
                    j = (i + 1) % len(f.loops)
                    e3 = f.loops[j].vert.co - l.vert.co
                    eu = uvs[j] - uvs[i]
                    P.append((eu.x, eu.y)); T.append((e3.dot(au) * px_per_m, e3.dot(av) * px_per_m))
            if auv < 1e-12 or a3 < 1e-12:
                continue
            scale = math.sqrt(a3 / auv) * px_per_m
            P = np.array(P) * scale; T = np.array(T)
            M = T.T @ P
            U, S, Vt = np.linalg.svd(M)
            R = U @ Vt
            if np.linalg.det(R) < 0:
                rec["mirrored"] += 1
            pts = []
            for f in faces:
                for l in f.loops:
                    q = np.array(l[uvl].uv) * scale
                    pts.append(R @ q)
            pts = np.array(pts)
            isl.append({"ob": ob.name, "faces": [f.index for f in faces], "pts": pts, "min": pts.min(0), "max": pts.max(0)})
        bm.free()
    rec["islands"] = len(isl)
    # 棚に並べる（高い順）
    for W in widths:
        x = y = shelf = 0
        ok = True
        order = sorted(range(len(isl)), key=lambda k: -(isl[k]["max"][1] - math.floor(isl[k]["min"][1])))
        for k in order:
            it = isl[k]
            w = int(math.ceil(it["max"][0] - math.floor(it["min"][0]))) + 2 * pad
            h = int(math.ceil(it["max"][1] - math.floor(it["min"][1]))) + 2 * pad
            if w > W:
                ok = False; break
            if x + w > W:
                x = 0; y += shelf; shelf = 0
            it["off"] = (x + pad - math.floor(it["min"][0]), y + pad - math.floor(it["min"][1]))
            x += w; shelf = max(shelf, h)
        H = y + shelf
        if ok and H <= W * 2:
            break
    H = (H + 3) // 4 * 4
    # 書き戻す
    by_ob = {}
    for it in isl:
        by_ob.setdefault(it["ob"], []).append(it)
    for ob in objs:
        bm = bmesh.new(); bm.from_mesh(ob.data); bm.faces.ensure_lookup_table()
        uvl = bm.loops.layers.uv.active
        for it in by_ob.get(ob.name, []):
            k = 0
            for fi in it["faces"]:
                for l in bm.faces[fi].loops:
                    p = it["pts"][k] + np.array(it["off"]); k += 1
                    l[uvl].uv = (p[0] / W, p[1] / H)
        bm.to_mesh(ob.data); bm.free()
    # 密度の点検（面ごとの 3D 面積と UV 面積の比）
    errs = []
    for ob in objs:
        bm = bmesh.new(); bm.from_mesh(ob.data); uvl = bm.loops.layers.uv.active
        for f in bm.faces:
            a3 = f.calc_area()
            if a3 < 1e-5:
                continue
            uvs = [Vector((l[uvl].uv.x * W, l[uvl].uv.y * H)) for l in f.loops]
            s = 0.0
            for i in range(len(uvs)):
                j = (i + 1) % len(uvs)
                s += uvs[i].x * uvs[j].y - uvs[j].x * uvs[i].y
            d = math.sqrt(abs(s) * 0.5 / a3) / px_per_m
            errs.append((d, a3))
        bm.free()
    if errs:
        d = np.array([e[0] for e in errs]); w = np.array([e[1] for e in errs])
        rec["density_mean"] = float((d * w).sum() / w.sum())
        rec["density_p05"] = float(np.percentile(d, 5)); rec["density_p95"] = float(np.percentile(d, 95))
    rec["atlas"] = [W, H]
    return W, H, rec


# ---------------------------------------------------------------- 焼き付け（Cycles）
def _bake_setup(samples):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    sc.render.bake.margin = 0
    sc.render.bake.use_clear = False
    return sc


def new_image(name, W, H, float_buffer=True, fill=(0, 0, 0, 0)):
    img = bpy.data.images.get(name)
    if img is not None:
        bpy.data.images.remove(img)
    img = bpy.data.images.new(name, W, H, alpha=True, float_buffer=float_buffer)
    img.colorspace_settings.name = 'Non-Color'
    px = np.empty(W * H * 4, dtype=np.float32); px[:] = np.tile(np.array(fill, dtype=np.float32), W * H)
    img.pixels.foreach_set(px)
    return img


def image_array(img):
    W, H = img.size
    a = np.empty(W * H * 4, dtype=np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(H, W, 4)


def _set_pass(mat, img, kind, role_value=0.0):
    """マテリアルの中身を、焼き付ける物に入れ替える（書き出しの FBX はマテリアルの名前だけを使う）。"""
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = img
    nt.nodes.active = tex
    if kind == "AO":
        bsdf = nt.nodes.new("ShaderNodeBsdfDiffuse")
        nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
        return
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Strength"].default_value = 1.0
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    if kind == "POS":
        nt.links.new(geo.outputs["Position"], em.inputs["Color"])
    elif kind == "NRM":
        nt.links.new(geo.outputs["Normal"], em.inputs["Color"])
    elif kind == "ROLE":
        # 赤＝面の役割、緑＝物の種類（Object Info の pass_index ÷ 16。2026-12-10 スポーツ寄りの描き込みで足した。設定していない物は 0）
        oi = nt.nodes.new("ShaderNodeObjectInfo")
        mul = nt.nodes.new("ShaderNodeMath"); mul.operation = 'DIVIDE'; mul.inputs[1].default_value = 16.0
        nt.links.new(oi.outputs["Object Index"], mul.inputs[0])
        comb = nt.nodes.new("ShaderNodeCombineXYZ"); comb.inputs["X"].default_value = role_value
        nt.links.new(mul.outputs[0], comb.inputs["Y"])
        nt.links.new(comb.outputs[0], em.inputs["Color"])
    elif kind == "EDGE":
        bev = nt.nodes.new("ShaderNodeBevel"); bev.samples = 16
        bev.inputs["Radius"].default_value = mat.get("pcl_bevel", 0.03)
        dot = nt.nodes.new("ShaderNodeVectorMath"); dot.operation = 'DOT_PRODUCT'
        nt.links.new(bev.outputs["Normal"], dot.inputs[0]); nt.links.new(geo.outputs["Normal"], dot.inputs[1])
        comb = nt.nodes.new("ShaderNodeCombineXYZ")
        nt.links.new(dot.outputs["Value"], comb.inputs["X"])
        nt.links.new(geo.outputs["Pointiness"], comb.inputs["Y"])
        nt.links.new(comb.outputs[0], em.inputs["Color"])


def bake_pass(objs, img, kind, samples=1, roles=None, hide=()):
    """objs の面だけを img に焼く（use_clear=False なので、前に焼いた所は残る）。hide の物は、描かない（さえぎらない）。"""
    sc = _bake_setup(samples)
    mats = set()
    for ob in objs:
        for m in ob.data.materials:
            mats.add(m)
    for m in mats:
        _set_pass(m, img, kind, roles.get(m.name, 0.0) if roles else 0.0)
    saved = {o.name: o.hide_render for o in bpy.context.scene.objects}
    for o in hide:
        o.hide_render = True
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for ob in objs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    t0 = time.time()
    bpy.ops.object.bake(type='AO' if kind == "AO" else 'EMIT', margin=0, use_clear=False)
    for o in bpy.context.scene.objects:
        o.hide_render = saved.get(o.name, False)
    return time.time() - t0


# ---------------------------------------------------------------- 画像の処理（numpy）
BAYER4 = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], dtype=np.float32) + 0.5) / 16.0


def bayer(H, W):
    return np.tile(BAYER4, (H // 4 + 1, W // 4 + 1))[:H, :W]


def dilate_fill(arr, cov, steps=6):
    """覆っていない画素を、となりの覆った画素の値で埋める（Point とミップマップで、島の外の色がにじまないように）。"""
    a = arr.copy(); c = cov.copy()
    for _ in range(steps):
        acc = np.zeros_like(a); n = np.zeros(c.shape, dtype=np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            sh = np.roll(np.roll(c, dy, 0), dx, 1)
            sa = np.roll(np.roll(a, dy, 0), dx, 1)
            m = sh & ~c
            acc[m] += sa[m]; n[m] += 1
        new = n > 0
        a[new] = acc[new] / n[new][..., None] if a.ndim == 3 else acc[new] / n[new]
        c = c | new
    return a, c


def edge_distance(mask, maxd=4):
    """mask の中で、mask の外（または覆っていない所）までの距離（4近傍、maxd で打ち切り）。"""
    d = np.full(mask.shape, maxd, dtype=np.int32)
    cur = mask.copy()
    for k in range(maxd):
        inner = cur & np.roll(cur, 1, 0) & np.roll(cur, -1, 0) & np.roll(cur, 1, 1) & np.roll(cur, -1, 1)
        d[cur & ~inner] = k
        cur = inner
    d[~mask] = -1
    return d


def save_png(path, rgb, alpha=None):
    """rgb：H×W×3（0〜1、sRGB の値）。下の行から（Blender・Unity の UV と同じ）。"""
    H, W = rgb.shape[:2]
    img = bpy.data.images.new("save_tmp", W, H, alpha=True)
    a = np.ones((H, W, 4), dtype=np.float32)
    a[..., :3] = np.clip(rgb, 0, 1)
    if alpha is not None:
        a[..., 3] = alpha
    img.pixels.foreach_set(a.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def load_png(path):
    img = bpy.data.images.load(path)
    img.colorspace_settings.name = 'Non-Color'  # 値をそのまま読む（sRGB の値のまま）
    a = image_array(img).copy()
    bpy.data.images.remove(img)
    return a


def srgb_to_lin(c):
    c = np.asarray(c, dtype=np.float32)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lin_to_srgb(c):
    c = np.clip(np.asarray(c, dtype=np.float32), 0, None)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


def hexcol(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], dtype=np.float32)


# ---------------------------------------------------------------- 点検（Blender の中）
def check_mesh(ob):
    """穴（開いた辺）、3枚以上の面が付く辺、向きが食い違う辺、体積の向き、三角形の数（同じ位置の頂点をつないで数える）。"""
    me = ob.data
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6)
    open_e = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    nonman = sum(1 for e in bm.edges if len(e.link_faces) > 2)
    flipped = 0
    for e in bm.edges:
        if len(e.link_faces) != 2:
            continue
        f1, f2 = e.link_faces
        # 正しい向きなら、2つの面は、その辺を逆の向きにたどる
        def dirn(f):
            vs = [v for v in f.verts]
            for i in range(len(vs)):
                if vs[i] == e.verts[0] and vs[(i + 1) % len(vs)] == e.verts[1]:
                    return 1
                if vs[i] == e.verts[1] and vs[(i + 1) % len(vs)] == e.verts[0]:
                    return -1
            return 0
        if dirn(f1) == dirn(f2):
            flipped += 1
    vol = 0.0
    for f in bm.faces:
        vs = [v.co for v in f.verts]
        for i in range(1, len(vs) - 1):
            vol += vs[0].dot(vs[i].cross(vs[i + 1])) / 6.0
    tris = sum(len(f.verts) - 2 for f in bm.faces)
    shells = len(bm.verts) and _count_shells(bm)
    bm.free()
    return {"tris": tris, "open_edges": open_e, "nonmanifold_edges": nonman, "flipped_edges": flipped, "volume_m3": round(vol, 5), "shells": shells}


def bad_edges(ob, limit=12):
    """穴（開いた辺）と、3枚以上の面が付く辺の位置（点検で 0 にならないときの手がかり）。"""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-6)
    out = []
    for e in bm.edges:
        n = len(e.link_faces)
        if n != 2:
            c = (e.verts[0].co + e.verts[1].co) / 2
            out.append({"faces": n, "at": [round(c.x, 3), round(c.y, 3), round(c.z, 3)], "len": round(e.calc_length(), 4)})
            if len(out) >= limit:
                break
    bm.free()
    return out


def _count_shells(bm):
    seen = set(); n = 0
    for v in bm.verts:
        if v.index in seen:
            continue
        n += 1; stack = [v]; seen.add(v.index)
        while stack:
            x = stack.pop()
            for e in x.link_edges:
                o = e.other_vert(x)
                if o.index not in seen:
                    seen.add(o.index); stack.append(o)
    return n


def check_symmetry(ob, tol=1e-4):
    """頂点を左右（x）に映して、相手がない頂点の数。"""
    pts = np.array([tuple(v.co) for v in ob.data.vertices])
    if len(pts) == 0:
        return 0
    key = {tuple(np.round(p / tol).astype(int)) for p in pts}
    miss = 0
    for p in pts:
        q = np.round(np.array([-p[0], p[1], p[2]]) / tol).astype(int)
        ok = False
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    if (q[0] + dx, q[1] + dy, q[2] + dz) in key:
                        ok = True; break
                if ok: break
            if ok: break
        if not ok:
            miss += 1
    return miss


# ---------------------------------------------------------------- 書き出し
def _turn180(objs):
    """Z のまわりに 180°（形のデータと位置）。Blender の FBX の書き出しは「前＝−Y」を Unity の +Z にするので、+Y を前に作った形を、書き出す間だけ回す。"""
    R = Matrix.Rotation(math.pi, 4, 'Z')
    for o in objs:
        o.data.transform(R)
        o.location = (R @ Vector(o.location).to_4d()).to_3d()
        o.data.update()


def drop_unused_slots(ob):
    """使っていないマテリアルの枠を除く（Unity は使われた枠だけをサブメッシュにするので、名前と面の対応がずれないように）。"""
    me = ob.data
    used = sorted({p.material_index for p in me.polygons})
    if used == list(range(len(me.materials))):
        return
    mats = [me.materials[i] for i in used]
    remap = {old: new for new, old in enumerate(used)}
    idx = [remap[p.material_index] for p in me.polygons]
    me.materials.clear()
    for m in mats:
        me.materials.append(m)
    for p, i in zip(me.polygons, idx):
        p.material_index = i


def role_tris(ob):
    """マテリアルの名前ごとの三角形の数（Unity のサブメッシュと比べる）。"""
    d = {}
    for p in ob.data.polygons:
        n = ob.data.materials[p.material_index].name
        d[n] = d.get(n, 0) + len(p.vertices) - 2
    return d


def export_fbx(path, objs):
    """塊A で確かめた設定：前（+Y）→ Unity +Z、上（+Z）→ +Y、右（+X）→ +X、1m → 0.25、根の回転なし。"""
    for o in objs:
        drop_unused_slots(o)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    os.makedirs(os.path.dirname(path), exist_ok=True)
    _turn180(objs)
    try:
        bpy.ops.export_scene.fbx(
            filepath=path, use_selection=True, object_types={'MESH', 'EMPTY'},
            global_scale=0.25, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
            axis_forward='-Z', axis_up='Y', bake_space_transform=True,
            use_mesh_modifiers=True, mesh_smooth_type='OFF', use_tspace=False, use_triangles=True,
            use_custom_props=False, add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False,
            use_metadata=False)
    finally:
        _turn180(objs)


def write_json(path, data):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)


def symmetry_missing_at(ob, tol=1e-4, limit=16):
    """左右（x）に映して相手がない頂点の位置（点検の手がかり）。"""
    pts = np.array([tuple(v.co) for v in ob.data.vertices])
    key = {tuple(np.round(p / tol).astype(int)) for p in pts}
    out = []
    for p in pts:
        q = np.round(np.array([-p[0], p[1], p[2]]) / tol).astype(int)
        if not any((q[0] + dx, q[1] + dy, q[2] + dz) in key for dx in (-1, 0, 1) for dy in (-1, 0, 1) for dz in (-1, 0, 1)):
            out.append([round(float(x), 4) for x in p])
            if len(out) >= limit:
                break
    return out
