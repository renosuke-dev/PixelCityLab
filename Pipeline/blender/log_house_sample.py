# -*- coding: utf-8 -*-
"""
2026-12-18 Phase 2 ログハウス：Meshy の見本（GLB）を測り、大きさだけそろえて Unity に置ける形にする
（指示：Docs/指示_Phase2_ログハウス_見本を測って建物の仕組みで作る_20261218.md）。見本はゲームに入れない（比べる相手）。
GLB は読むだけ（SourceArt の物は変えない）。

  --stage INFO    ：取り込み、外枠・材質・絵の確かめ、4方向と上からの、平行投影の色の絵（向きを決めるため）
  --stage MEASURE ：向きと倍率をそろえ（扉の高さ＝住宅の決定版の扉 64ドット）、面ごとに、1ドット（3.125cm）おきの視線で
                    奥行きの図と色の図を作り（npy・png）、測った数字を JSON に書く
  --stage EXPORT  ：そろえた形を FBX（1m → 0.25マス）と色の絵（Meshy の絵のまま）で書き出す

使い方（PixelCityLab のフォルダから）：
  blender --background --factory-startup --python Pipeline/blender/log_house_sample.py -- --stage INFO --glb <GLB> --out <フォルダ>
"""
import os, sys, math, json, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
import pcl_lib as L

A = L.parse_args()
OUT = os.path.abspath(A.get("out", "Pipeline/blender/out/log_house"))
os.makedirs(OUT, exist_ok=True)
DOT = 1.0 / 32.0
R = {"script": "log_house_sample.py"}


def import_glb(path):
    L.reset_scene()
    bpy.context.scene.view_settings.view_transform = 'Standard'
    bpy.ops.import_scene.gltf(filepath=path)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    assert len(meshes) == 1, "メッシュが1つでない：%d" % len(meshes)
    ob = meshes[0]
    for o in list(bpy.context.scene.objects):
        if o != ob:
            bpy.data.objects.remove(o)
    ob.parent = None
    ob.data.transform(ob.matrix_world); ob.matrix_world = Matrix.Identity(4)
    ob.name = "LogSample"; ob.data.name = "LogSample"
    me = ob.data
    co = np.array([tuple(v.co) for v in me.vertices])
    R["glb_in_blender"] = {"verts": len(co), "tris": len(me.polygons), "min": co.min(0).round(4).tolist(), "max": co.max(0).round(4).tolist(),
                           "materials": [m.name for m in me.materials]}
    img = None
    for l in me.materials[0].node_tree.links:
        if l.from_node.type == 'TEX_IMAGE' and l.from_node.image is not None:
            R.setdefault("images", {})[l.to_node.type + ":" + l.to_socket.name] = {"name": l.from_node.image.name, "size": list(l.from_node.image.size)}
            if l.to_node.type == 'BSDF_PRINCIPLED' and l.to_socket.name == "Base Color":
                img = l.from_node.image
    return ob, img


def tri_arrays(ob):
    me = ob.data; me.calc_loop_triangles()
    tri = np.array([tuple(t.vertices) for t in me.loop_triangles], dtype=np.int64)
    co = np.array([tuple(v.co) for v in me.vertices])
    return tri, co


class Sampler:
    """面の上の点の色（UV から、色の絵を最近傍で読む）。"""
    def __init__(self, ob, img):
        me = ob.data; me.calc_loop_triangles(); self.me = me
        self.tris = [t for t in me.loop_triangles]
        uv = me.uv_layers.active.data
        self.uv = np.array([[tuple(uv[l].uv) for l in t.loops] for t in self.tris])
        self.co = np.array([[tuple(me.vertices[v].co) for v in t.vertices] for t in self.tris])
        w, h = img.size; self.w, self.h = w, h
        px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
        self.px = px
        # BVH の面の番号 → loop_triangles の番号（BVH を loop_triangles から作る）
        self.bvh = BVHTree.FromPolygons([tuple(v.tolist()) for v in self.co.reshape(-1, 3)], [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(self.tris))], all_triangles=True)

    def color(self, i, p):
        a, b, c = self.co[i]; v0, v1, v2 = b - a, c - a, np.array(p) - a
        d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1
        den = d00 * d11 - d01 * d01
        if abs(den) < 1e-20:
            return np.zeros(3)
        v = (d11 * d20 - d01 * d21) / den; w = (d00 * d21 - d01 * d20) / den; u = 1 - v - w
        t = u * self.uv[i][0] + v * self.uv[i][1] + w * self.uv[i][2]
        x = int(np.clip((t[0] % 1.0) * self.w, 0, self.w - 1)); y = int(np.clip((t[1] % 1.0) * self.h, 0, self.h - 1))
        return self.px[y, x, :3]

    def grid(self, origin, right, up, normal, nx, ny, step, maxd):
        """面の外（normal の側）から、内へ向けた視線の格子。返り値：奥行き（origin の面から内へ。当たらなければ nan）、色（sRGB 0〜1）、当たった面の向き。"""
        dep = np.full((ny, nx), np.nan); col = np.zeros((ny, nx, 3)); nrm = np.zeros((ny, nx, 3))
        o = Vector(origin); r = Vector(right); u = Vector(up); n = Vector(normal); d = -n
        for j in range(ny):
            for i in range(nx):
                p = o + r * ((i + 0.5) * step) + u * ((j + 0.5) * step)
                hit, hn, fi, dist = self.bvh.ray_cast(p, d, maxd)
                if hit is None:
                    continue
                dep[j, i] = dist; col[j, i] = self.color(fi, hit); nrm[j, i] = tuple(hn)
        return dep, col, nrm


def save_rgb(path, rgb):
    """rgb：行 0 が下の配列（save_png と同じ向き）。値は絵の画素のまま（sRGB）。"""
    L.save_png(path, np.clip(rgb, 0, 1))


def save_gray(path, v, lo, hi):
    a = np.where(np.isnan(v), 0.0, np.clip((hi - v) / max(1e-6, hi - lo), 0, 1))
    L.save_png(path, np.repeat(a[:, :, None], 3, axis=2))


def stage_info():
    ob, img = import_glb(A["glb"])
    tri, co = tri_arrays(ob); mn, mx = co.min(0), co.max(0)
    R["bbox"] = {"min": mn.round(4).tolist(), "max": mx.round(4).tolist(), "size": (mx - mn).round(4).tolist()}
    L.log("外枠", R["bbox"], "絵", R.get("images"))
    S = Sampler(ob, img); step = 0.01
    views = {
        "x_minus": (Vector((mn[0] - 0.1, mx[1], mn[2])), Vector((0, -1, 0)), Vector((0, 0, 1)), Vector((-1, 0, 0)), mx[1] - mn[1], mx[2] - mn[2]),
        "x_plus": (Vector((mx[0] + 0.1, mn[1], mn[2])), Vector((0, 1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0)), mx[1] - mn[1], mx[2] - mn[2]),
        "y_minus": (Vector((mn[0], mn[1] - 0.1, mn[2])), Vector((1, 0, 0)), Vector((0, 0, 1)), Vector((0, -1, 0)), mx[0] - mn[0], mx[2] - mn[2]),
        "y_plus": (Vector((mx[0], mx[1] + 0.1, mn[2])), Vector((-1, 0, 0)), Vector((0, 0, 1)), Vector((0, 1, 0)), mx[0] - mn[0], mx[2] - mn[2]),
        "z_plus": (Vector((mn[0], mn[1], mx[2] + 0.1)), Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)), mx[0] - mn[0], mx[1] - mn[1]),
    }
    for k, (o, r, u, n, W, H) in views.items():
        nx, ny = int(W / step) + 1, int(H / step) + 1
        dep, col, _ = S.grid(o, r, u, n, nx, ny, step, 10.0)
        save_rgb(os.path.join(OUT, "info_%s.png" % k), col)
        L.log(k, nx, ny, "当たり", int(np.isfinite(dep).sum()))
    L.write_json(os.path.join(OUT, "info.json"), R)


# ---------------------------------------------------------------- そろえる
def normalize(ob):
    """★向きと倍率：A の --front（GLB での正面の向き。x_minus など）を Blender の −Y（Unity の −Z）へ。--scale で大きさ（扉の高さから求めた倍率）。足元＝0、左右・前後は外枠の中心。"""
    front = A.get("front", "y_minus"); s = float(A.get("scale", "1"))
    rot = {"y_minus": 0.0, "x_plus": 90.0, "y_plus": 180.0, "x_minus": -90.0}[front]
    me = ob.data
    me.transform(Matrix.Rotation(math.radians(rot), 4, 'Z'))
    me.transform(Matrix.Scale(s, 4))
    tri, co = tri_arrays(ob); mn, mx = co.min(0), co.max(0)
    cx = float(A.get("centerx", "nan")); cy = float(A.get("centery", "nan"))
    me.transform(Matrix.Translation(Vector((-(mn[0] + mx[0]) / 2 if math.isnan(cx) else -cx, -(mn[1] + mx[1]) / 2 if math.isnan(cy) else -cy, -mn[2]))))
    me.update()
    tri, co = tri_arrays(ob); mn, mx = co.min(0), co.max(0)
    R["normalized"] = {"front": front, "rot_z": rot, "scale": s, "min_m": mn.round(4).tolist(), "max_m": mx.round(4).tolist(), "size_dots": ((mx - mn) * 32).round(1).tolist()}
    L.log("そろえた外枠（m）", mn.round(3), mx.round(3), "ドット", ((mx - mn) * 32).round(1))


def stage_measure():
    ob, img = import_glb(A["glb"]); normalize(ob)
    tri, co = tri_arrays(ob); mn, mx = co.min(0), co.max(0)
    S = Sampler(ob, img); step = DOT / float(A.get("sub", "1"))
    # 面ごと：外から内へ（正面＝−Y、右＝+X、後ろ＝+Y、左＝−X、上＝+Z）。格子は外枠より 8 ドット広く
    pad = 8 * DOT
    faces = {
        "front": (Vector((mn[0] - pad, mn[1] - 0.2, 0)), Vector((1, 0, 0)), Vector((0, 0, 1)), Vector((0, -1, 0)), mx[0] - mn[0] + 2 * pad, mx[2] + pad),
        "right": (Vector((mx[0] + 0.2, mn[1] - pad, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0)), mx[1] - mn[1] + 2 * pad, mx[2] + pad),
        "back": (Vector((mx[0] + pad, mx[1] + 0.2, 0)), Vector((-1, 0, 0)), Vector((0, 0, 1)), Vector((0, 1, 0)), mx[0] - mn[0] + 2 * pad, mx[2] + pad),
        "left": (Vector((mn[0] - 0.2, mx[1] + pad, 0)), Vector((0, -1, 0)), Vector((0, 0, 1)), Vector((-1, 0, 0)), mx[1] - mn[1] + 2 * pad, mx[2] + pad),
        "top": (Vector((mn[0] - pad, mn[1] - pad, mx[2] + 0.2)), Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1)), mx[0] - mn[0] + 2 * pad, mx[1] - mn[1] + 2 * pad),
        # 下から上へ（軒の裏・ポーチの屋根の裏）。地面より 1 ドット上から
        "bottom": (Vector((mn[0] - pad, mx[1] + pad, DOT)), Vector((1, 0, 0)), Vector((0, -1, 0)), Vector((0, 0, -1)), mx[0] - mn[0] + 2 * pad, mx[1] - mn[1] + 2 * pad),
    }
    if A.get("faces"):
        faces = {k: v for k, v in faces.items() if k in A["faces"].split(",")}
    for k, (o, r, u, n, W, H) in faces.items():
        nx, ny = int(math.ceil(W / step)), int(math.ceil(H / step))
        dep, col, nrm = S.grid(o, r, u, n, nx, ny, step, 20.0)
        dep = dep - (0.0 if k == "bottom" else 0.2)  # 外枠の面から内へ（top は いちばん高い所から下へ。bottom は地面＋1ドットから上へ）
        np.save(os.path.join(OUT, "m_%s_dep.npy" % k), dep); np.save(os.path.join(OUT, "m_%s_col.npy" % k), col); np.save(os.path.join(OUT, "m_%s_nrm.npy" % k), nrm)
        save_rgb(os.path.join(OUT, "m_%s_col.png" % k), col)
        fin = dep[np.isfinite(dep)]
        save_gray(os.path.join(OUT, "m_%s_dep.png" % k), dep, float(np.nanmin(dep)), float(np.nanpercentile(fin, 95)) if len(fin) else 1.0)
        R.setdefault("grids", {})[k] = {"nx": nx, "ny": ny, "origin": list(o), "right": list(r), "up": list(u), "step": step}
        L.log(k, nx, ny)
    # 断面：x＝一定（前後の面の丸太の段）、y＝一定（左右）
    L.write_json(os.path.join(OUT, "measure.json"), R)


def stage_export():
    ob, img = import_glb(A["glb"]); normalize(ob)
    me = ob.data
    bm = bmesh.new(); bm.from_mesh(me); nv = len(bm.verts)
    bm.free()
    # 色の絵は Meshy の物のまま（名前だけ変えて書き出す）
    tex = A["tex"]; os.makedirs(os.path.dirname(tex), exist_ok=True)
    img.filepath_raw = os.path.abspath(tex); img.file_format = 'PNG'; img.save()
    for m in me.materials:
        m.name = "Sample"
    L.export_fbx(os.path.abspath(A["fbx"]), [ob])
    R["check"] = L.check_mesh(ob)
    L.log("形の点検", R["check"])
    tri, co = tri_arrays(ob)
    R["export"] = {"fbx": A["fbx"], "tex": tex, "verts": len(me.vertices), "tris": len(tri), "img": list(img.size)}
    L.write_json(os.path.join(OUT, "export.json"), R)
    L.log("書き出し", R["export"])


st = A.get("stage", "INFO")
t0 = time.time()
{"INFO": stage_info, "MEASURE": stage_measure, "EXPORT": stage_export}[st]()
L.log("時間 %.1f 秒" % (time.time() - t0))
