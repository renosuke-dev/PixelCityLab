# -*- coding: utf-8 -*-
"""
塊A：流れの確認用の箱（2026-12-10）。
形を作る → 点検する → UV（1m＝64ドット）→ 焼き付け（AO）→ 絵 → FBX と絵を書き出す。Unity 側（BlenderCars.cs）が読み込み、Prefab にして点検する。

箱：長さ（前後、Y）2m・幅（X）1m・高さ（Z）0.5m。原点＝箱の中心の地面。
目印：前（+Y）に小さな箱、右（+X）に小さな箱（Unity で、前＝+Z、右＝+X に来るかを見る）。
子：「Wheel_FL」（円柱。原点＝車軸の中心。左前）。マテリアル：Box_A（箱）・Box_B（目印と円柱）。
"""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
import pcl_lib as L

args = L.parse_args()
OUT_FBX = args["fbx"]; OUT_PNG = os.path.join(args["texdir"], args["name"] + ".png"); OUT_REPORT = args["report"]

L.reset_scene()

# 箱
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
bmesh.ops.scale(bm, vec=(1.0, 2.0, 0.5), verts=bm.verts)
bmesh.ops.translate(bm, vec=(0, 0, 0.25), verts=bm.verts)
# 目印（前・右）
for c, s in (((0, 1.1, 0.25), (0.2, 0.2, 0.2)), ((0.6, 0, 0.25), (0.2, 0.2, 0.2))):
    g = bmesh.ops.create_cube(bm, size=1.0)
    vs = g["verts"]
    bmesh.ops.scale(bm, vec=s, verts=vs); bmesh.ops.translate(bm, vec=c, verts=vs)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = 1
box = L.mesh_object("Box", bm, mats=["Box_A", "Box_B"])

# 子：車輪（円柱、軸＝X）
bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=16, radius1=0.15, radius2=0.15, depth=0.1)
bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, 'Y'))
for f in bm.faces:
    f.material_index = 1
wheel = L.mesh_object("Wheel_FL", bm, parent=box, location=(-0.55, 0.7, 0.15), mats=["Box_A", "Box_B"])

objs = [box, wheel]
for ob in objs:
    L.triangulate(ob)
    L.smooth_by_angle(ob, 40)

# 点検
chk = {ob.name: L.check_mesh(ob) for ob in objs}
chk["Box_symmetry_missing"] = L.check_symmetry(box)  # 右の目印の分だけ、相手がない頂点が出る（意図どおり）

# UV
for ob in objs:
    L.mark_seams(ob)
L.unwrap(objs)
W, H, uvrec = L.layout_uv(objs)
L.log("atlas", W, H, uvrec)

# 焼き付け（AO と 位置）
cov_img = L.new_image("cov", W, H)
L.bake_pass(objs, cov_img, "ROLE", roles={"Box_A": 0.25, "Box_B": 0.75})
ao_img = L.new_image("ao", W, H, fill=(1, 1, 1, 0))
t_ao = L.bake_pass(objs, ao_img, "AO", samples=32)
nrm_img = L.new_image("nrm", W, H)
L.bake_pass(objs, nrm_img, "NRM")
cov = L.image_array(cov_img)
ao = L.image_array(ao_img)[..., 0]
nrm = L.image_array(nrm_img)[..., :3]
m = cov[..., 3] > 0.5
role = cov[..., 0]

# 絵：向きごとの色（外から見た向き）＋ 8ドットの格子 ＋ AO
col = np.zeros((H, W, 3), dtype=np.float32)
dirs = {"R": ((1, 0, 0), "#D04040"), "L": ((-1, 0, 0), "#40A040"), "F": ((0, 1, 0), "#4060D0"), "B": ((0, -1, 0), "#D0C040"), "T": ((0, 0, 1), "#E0E0E0"), "D": ((0, 0, -1), "#404040")}
best = np.full((H, W), -9.0)
for k, (d, h) in dirs.items():
    dp = nrm @ np.array(d, dtype=np.float32)
    sel = dp > best
    col[sel] = L.hexcol(h); best[sel] = dp[sel]
yy, xx = np.mgrid[0:H, 0:W]
grid = ((xx % 8) == 0) | ((yy % 8) == 0)
col[grid] *= 0.7
col[role > 0.5] = col[role > 0.5] * 0.5 + 0.25
col *= (0.6 + 0.4 * np.clip(ao, 0, 1))[..., None]
col, m2 = L.dilate_fill(col, m)
col[~m2] = 0
L.save_png(OUT_PNG, col)

L.export_fbx(OUT_FBX, objs)
L.log("三角形（マテリアルごと）", {ob.name: L.role_tris(ob) for ob in objs})
L.log("点検", chk)
L.write_json(OUT_REPORT, {"check": chk, "uv": uvrec, "bake_ao_s": round(t_ao, 2),
                          "expected_unity": {"Box_bounds_size": [0.25 * 1.2 + 0.0, 0.125, 0.25 * 2.3], "Wheel_FL_localPosition": [-0.55 * 0.25, 0.15 * 0.25, 0.7 * 0.25]}})
L.log("done")
