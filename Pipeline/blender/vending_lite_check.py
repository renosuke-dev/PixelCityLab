# -*- coding: utf-8 -*-
"""
2026-12-17 自動販売機（軽い形）の点検：Unity の Sample4VendingLite が書き出したメッシュ（--mesh。1行ごとの文字の表）を読み、
  ① 外から（水平より上の向き）1cm おきの視線で、面の裏だけが見える回数（穴・裏返った面が見える所） ② 突き抜ける三角形の組（触れているだけの物は数えない） ③ 閉じていない辺が、どこにあるか
を数える。視線の調べ方は、AIの形と同じ（ai_pixel_vending.visible_back）。
  blender --background --factory-startup --python Pipeline/blender/vending_lite_check.py -- --stage CHECK --glb none --mesh <表> --report <JSON>
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import intersect_ray_tri
import ai_pixel_vending as V
T3 = V.T3; L = V.L; A = V.A

v, f, mode = [], [], None
for line in open(A["mesh"]):
    q = line.split()
    if q[0] in ("V", "F"):
        mode = q[0]; continue
    if mode == "V":
        v.append((float(q[0]), float(q[2]), float(q[1])))        # Unity（y が上、左手系）→ Blender（z が上、右手系）
    else:
        f.append((int(q[0]), int(q[2]), int(q[1])))              # 軸を入れ替えたので、まわる向きも逆にする
me = bpy.data.meshes.new("Lite"); me.from_pydata(v, [], f); ob = bpy.data.objects.new("Lite", me); bpy.context.scene.collection.objects.link(ob)
bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5); bm.to_mesh(me)
R = {"tris": len(bm.faces), "verts": len(bm.verts)}
op = [e for e in bm.edges if e.is_boundary]
low = [e for e in op if all(abs(w.co.z - 0.09375) < 1e-4 for w in e.verts)]; leg = [e for e in op if all(w.co.z < 0.0939 for w in e.verts) and e not in low]
front = [e for e in op if all(abs(w.co.y + 0.390625) < 1e-4 for w in e.verts) and e not in low]
R["open_edges"] = {"total": len(op), "本体の下の縁・脚の上と下": len(low) + len(leg), "正面に接する、部品の裏の縁": len(front), "そのほか（ふたの裏・取り出し口の天井・作らない下の面）": len(op) - len(low) - len(leg) - len(front)}
bm.free(); me.update()
# ② 突き抜け：片方の辺が、もう片方の面の内側を横切る（端と縁の 1/1000 は除く）
tri, co = T3.tri_arrays(ob); b = BVHTree.FromPolygons(co.tolist(), tri.tolist(), all_triangles=True); pairs = [(i, j) for i, j in b.overlap(b) if i < j and not set(tri[i]) & set(tri[j])]


def cross(i, j):
    P = [Vector(co[k]) for k in tri[j]]
    for a, c in ((0, 1), (1, 2), (2, 0)):
        p, d = Vector(co[tri[i][a]]), Vector(co[tri[i][c]]) - Vector(co[tri[i][a]]); n = (P[1] - P[0]).cross(P[2] - P[0]); den = n.dot(d)
        if abs(den) < 1e-12:
            continue
        t = n.dot(P[0] - p) / den
        if not 1e-3 < t < 1 - 1e-3:
            continue
        x = p + d * t; ar = n.length; bc = [(P[(k + 1) % 3] - x).cross(P[(k + 2) % 3] - x).dot(n) / ar ** 2 for k in range(3)]
        if min(bc) > 1e-3:
            return True
    return False


hit = [(int(i), int(j)) for i, j in pairs if cross(i, j) or cross(j, i)]
R["crossing_pairs"] = len(hit); R["crossing_where"] = [co[tri[i]].mean(0).round(3).tolist() for i, _ in hit[:8]]
for name, test in (("above_horizon", lambda p: p >= 0), ("below_horizon", lambda p: p < 0)):
    dirs = [d for d in T3.VIEW_DIRS if test(d[1])]; keep = T3.VIEW_DIRS; T3.VIEW_DIRS = dirs
    if dirs:
        cnt, edge, n, h = V.visible_back(ob); R[name] = {"dirs": len(dirs), "rays": n, "hit": h, "back_seen": int(sum(cnt.values())), "faces": [[c, co[tri[i]].mean(0).round(3).tolist()] for i, c in sorted(cnt.items(), key=lambda kv: -kv[1])[:8]]}
    T3.VIEW_DIRS = keep
L.write_json(A["report"], R); L.log(R)
