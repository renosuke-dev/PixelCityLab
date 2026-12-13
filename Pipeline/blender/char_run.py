# -*- coding: utf-8 -*-
"""
2026-12-12 Phase 2 AIの形の試し（キャラ1人）：3D の走りを、ドット絵のコマにして、今の人物の板と並べる。
（新しい名前のスクリプト。ほかの Pipeline/blender のスクリプトの出力は変えない）

  --stage A：骨入りの GLB を取り込み、骨・重み・Running を確かめる。背の高さを今の人物（2倍の細かさ）に合わせ、
             指の骨を曲げて軽く握らせ（全部のコマで同じ握り）、走りを数字で確かめる（前へ進むか、1回りの長さとつながり、
             足の接地、頭の上下のぶれ、体の前への傾き、指の めり込み）。
  --stage B：平行投影で、1回りを等しい間隔で 10コマ、4つの向き（前・後ろ・左向き・右向き）を撮り（1ドットを 8×8 で撮る）、
             「3Dそのまま」（縮めただけ）と「3Dドット絵」（役割ごとに色をまとめる・明暗を弱める・輪郭の線）の絵を作り、コマを検査する。

使い方（PixelCityLab のフォルダから。Blender の設定を読まない・変えない。アドオンは足さない）：
  blender --background --factory-startup --python Pipeline/blender/char_run.py -- --stage A|B --glb <GLB> \
    --report <JSON> [--work <撮った物の作業フォルダ>] [--tex <絵のフォルダ>] [--name <名前>]

2026-12-13 足した引数（キャラ2人目・アニメ調。省いたときは 1人目と同じ動き＝1人目の出力は変わらない）：
  --char runner1|anime1（色の役割・顔の作り）、--action <動きの名前>（既定 Running）、
  --outname <絵の名前の頭>（既定 person_runner3d → _pix.png・_raw.png）、--raw 0|1（3Dそのままの絵を書くか。既定 1）。
  --stage A は、体つき（頭の高さ・肩の幅・脚の長さ）と、腕と体・脚どうしの近さ（10コマ）も数える。
  --stage C2：1人目ドット絵・2人目ドット絵（Running）・2人目ドット絵（Run_03）のコマの表と動く絵（--tex --cap --date）。

決まり（今の人物の板 PersonBillboard ＋ Person_Man_2x から読んだ物）：
- 1コマ 128×128 ドット（板 0.5マス＝2m）、1m＝64ドット、足元＝板の下の中央、背丈 112ドット（1.75m）。
- 向き：前・後ろ・左向き・右向き（右向き＝画面の右を向く絵＝カメラが人物の右手の側）。今の人物の絵は水平に見た絵（見下ろさない）。
- GLB は読むだけ（上書きしない）。色の絵だけを使う（金属とざらつきの絵・凹凸の絵は使わない）。
"""
import os, sys, math, json, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix, Quaternion
from mathutils.bvhtree import BVHTree
import pcl_lib as L

A = L.parse_args()
STAGE = A.get("stage", "A").upper()
GLB = A["glb"]
NAME = A.get("name", "Char_Runner")
WORK = A.get("work")
REPORT = A.get("report")
PX_PER_M = 64
CELL = 128
HEIGHT_DOTS = 112                     # 今の人物（2倍の細かさ）の背丈
HEIGHT_M = HEIGHT_DOTS / PX_PER_M     # 1.75m
NFRAMES = 10
ACTION = A.get("action", "Running")
CHAR = A.get("char", "runner1")
OUTNAME = A.get("outname", "person_runner3d")
SAVE_RAW = A.get("raw", "1") == "1"
R = {"glb": os.path.basename(GLB), "stage": STAGE, "name": NAME}
if CHAR != "runner1" or ACTION != "Running":
    R.update({"char": CHAR, "action": ACTION, "outname": OUTNAME})
T0 = time.time()

# 握り（度）。指の付け根・中・先。走るときの軽い握り（力まない）
CURL = {"Index": (60, 75, 45), "Middle": (65, 80, 45), "Ring": (70, 80, 45), "Pinky": (70, 80, 45)}
THUMB = {"flex": (0, 15, 20)}   # 親指の中と先の曲げ（付け根は、先が人さし指に乗る向きを探す）

FINGERS = ("Index", "Middle", "Ring", "Pinky", "Thumb")


def bname(side, part):
    return "mixamorig:%s%s" % (side, part)


# ---------------------------------------------------------------- 取り込み
def load():
    L.reset_scene()
    bpy.ops.import_scene.gltf(filepath=GLB)
    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    assert len(arm) == 1, "骨組みが1つでない"
    arm = arm[0]
    body = [o for o in bpy.data.objects if o.type == 'MESH' and o.parent == arm]
    assert len(body) == 1, "骨組みに付いた形が1つでない"
    body = body[0]
    extra = [o.name for o in bpy.data.objects if o not in (arm, body)]
    for o in list(bpy.data.objects):
        if o not in (arm, body):
            bpy.data.objects.remove(o)
    R["extra_objects_removed"] = extra   # 取り込みが作る骨の表示用の形（Icosphere）
    me = body.data
    R["mesh"] = {"verts": len(me.vertices), "tris": len(me.polygons), "vgroups": len(body.vertex_groups),
                 "modifiers": [m.type for m in body.modifiers]}
    R["bones"] = len(arm.data.bones)
    R["bones_mixamorig"] = sum(1 for b in arm.data.bones if b.name.startswith("mixamorig:"))
    # 重み
    nz = 0; mx = 0
    for v in me.vertices:
        n = sum(1 for g in v.groups if g.weight > 0)
        nz += n > 0; mx = max(mx, n)
    R["weights"] = {"weighted_verts": nz, "max_influences": mx}
    # 動き：Running だけにする（NLA の Walking と Running は外す）
    ad = arm.animation_data
    R["actions"] = {a.name: [round(a.frame_range[0], 3), round(a.frame_range[1], 3)] for a in bpy.data.actions}
    for t in list(ad.nla_tracks):
        ad.nla_tracks.remove(t)
    act = bpy.data.actions[ACTION]
    ad.action = act
    if hasattr(ad, "action_slot") and ad.action_slot is None and len(act.slots):
        ad.action_slot = act.slots[0]
    sc = bpy.context.scene
    R["fps"] = sc.render.fps / sc.render.fps_base
    # 色の絵
    base = None
    for l in me.materials[0].node_tree.links:
        if l.to_node.type == 'BSDF_PRINCIPLED' and l.to_socket.name == "Base Color" and l.from_node.type == 'TEX_IMAGE':
            base = l.from_node.image
    assert base is not None, "色の絵が見つからない"
    R["base_image"] = {"name": base.name, "size": list(base.size)}
    return arm, body, act, base


def fcurves(act):
    out = []
    try:
        for layer in act.layers:
            for strip in layer.strips:
                for cb in strip.channelbags:
                    out += [(cb, fc) for fc in cb.fcurves]
    except AttributeError:
        out = [(None, fc) for fc in act.fcurves]
    return out


def key_times(act):
    return sorted(set(round(k.co[0], 4) for _, fc in fcurves(act) for k in fc.keyframe_points))


def set_frame(f):
    sc = bpy.context.scene
    fi = math.floor(f)
    sc.frame_set(int(fi), subframe=float(f - fi))


def world_verts(body):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg)
    m = ev.to_mesh()
    n = len(m.vertices)
    co = np.empty(n * 3, dtype=np.float64); m.vertices.foreach_get("co", co)
    ev.to_mesh_clear()
    co = co.reshape(n, 3)
    M = np.array(body.matrix_world)
    return co @ M[:3, :3].T + M[:3, 3]


def dominant_bone(body):
    me = body.data
    names = [g.name for g in body.vertex_groups]
    dom = np.full(len(me.vertices), -1, dtype=np.int32); w = np.zeros(len(me.vertices))
    for v in me.vertices:
        for g in v.groups:
            if g.weight > w[v.index]:
                w[v.index] = g.weight; dom[v.index] = g.group
    return dom, names


def rest_height(arm, body):
    arm.data.pose_position = 'REST'
    bpy.context.view_layer.update()
    co = world_verts(body)
    arm.data.pose_position = 'POSE'
    bpy.context.view_layer.update()
    return co


# ---------------------------------------------------------------- 握り
def grip(arm, act):
    """指の骨の動きを外し、全部のコマで同じ握りにする（骨の休みの向きからの回転。手の甲の向きは走りのまま）。"""
    rest = arm.data.bones
    info = {"removed_finger_fcurves": 0, "action_finger_max_deg": 0.0}
    # 走りの中の、指の動きの大きさ（休みの向きからの角度の最大）を記録してから外す
    for cb, fc in list(fcurves(act)):
        if any(("Hand%s" % f) in fc.data_path for f in FINGERS):
            if fc.data_path.endswith("rotation_quaternion") and fc.array_index == 0:
                for k in fc.keyframe_points:
                    w = max(-1.0, min(1.0, abs(k.co[1])))
                    info["action_finger_max_deg"] = max(info["action_finger_max_deg"], round(math.degrees(2 * math.acos(w)), 1))
            cb.fcurves.remove(fc)
            info["removed_finger_fcurves"] += 1
    for pb in arm.pose.bones:
        if any(("Hand%s" % f) in pb.name for f in FINGERS):
            pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
            pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = Quaternion()
    for side in ("Left", "Right"):
        hand = rest[bname(side, "Hand")]
        mid = rest[bname(side, "HandMiddle1")]
        idx = rest[bname(side, "HandIndex1")]
        pky = rest[bname(side, "HandPinky1")]
        hand_dir = (mid.head_local - hand.head_local).normalized()
        across = (pky.head_local - idx.head_local).normalized()
        palm = hand_dir.cross(across).normalized()
        # 手のひら＝体の側（休みの姿勢は A の字。親指が前）
        toward_body = Vector((-math.copysign(1.0, hand.head_local.x), 0, 0))
        if palm.dot(toward_body) < 0:
            palm = -palm
        info[side + "_palm_normal"] = [round(v, 3) for v in palm]
        for f, angs in CURL.items():
            for j in range(3):
                b = rest[bname(side, "Hand%s%d" % (f, j + 1))]
                d = (b.tail_local - b.head_local).normalized()
                ax = d.cross(palm).normalized()
                ax_l = b.matrix_local.to_3x3().inverted() @ ax
                pb = arm.pose.bones[b.name]
                pb.rotation_mode = 'QUATERNION'
                pb.rotation_quaternion = Quaternion(ax_l, math.radians(angs[j]))
        # 親指：先が、曲げた人さし指の中の節の横（親指の側へ 1cm）に乗るように、付け根の向きを探す（2つの軸。先の2節は軽く曲げる）
        for j in (1, 2):
            b = rest[bname(side, "HandThumb%d" % (j + 1))]
            d = (b.tail_local - b.head_local).normalized()
            ax = d.cross(palm).normalized()
            pb = arm.pose.bones[b.name]; pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = Quaternion(b.matrix_local.to_3x3().inverted() @ ax, math.radians(THUMB["flex"][j]))
        b1 = rest[bname(side, "HandThumb1")]
        d1 = (b1.tail_local - b1.head_local).normalized()
        pb1 = arm.pose.bones[b1.name]; pb1.rotation_mode = 'QUATERNION'
        hand_name = bname(side, "Hand")

        def chain(name, mats):
            """手を休みの位置に置いたときの、骨の位置（骨組みの空間）。親から順に、休みの差×自分の回転。"""
            if name in mats:
                return mats[name]
            bn = rest[name]
            if name == hand_name:
                M = bn.matrix_local.copy()
            else:
                M = chain(bn.parent.name, mats) @ (bn.parent.matrix_local.inverted() @ bn.matrix_local) @ arm.pose.bones[name].rotation_quaternion.to_matrix().to_4x4()
            mats[name] = M
            return M

        def ends(name, mats):
            M = chain(name, mats); ln = rest[name].length
            return M.translation, M @ Vector((0, ln, 0))

        R3 = b1.matrix_local.to_3x3().inverted()

        def cost_of(rv):
            ang = rv.length
            q = Quaternion(R3 @ (rv / ang), ang) if ang > 1e-6 else Quaternion()
            pb1.rotation_quaternion = q
            mats = {}
            i1 = ends(bname(side, "HandIndex1"), mats); i2 = ends(bname(side, "HandIndex2"), mats)
            m1 = ends(bname(side, "HandMiddle1"), mats); m2 = ends(bname(side, "HandMiddle2"), mats)
            p1 = ends(bname(side, "HandPinky1"), mats)
            mid = (i2[0] + i2[1]) / 2
            thumb_side = (i1[0] - p1[0]).normalized()
            target = mid + thumb_side * 0.010 / arm.scale[0]
            tip = ends(bname(side, "HandThumb3"), mats)[1]
            pen = 0.0
            for tb in ("HandThumb2", "HandThumb3"):
                h_, t_ = ends(bname(side, tb), mats)
                for t in (0.0, 0.5, 1.0):
                    pt = h_.lerp(t_, t)
                    for fh, ft in (i1, i2, m1, m2):
                        v = ft - fh; u = max(0.0, min(1.0, (pt - fh).dot(v) / max(v.length_squared, 1e-9)))
                        dd = (pt - (fh + v * u)).length * arm.scale[0]
                        pen += max(0.0, 0.012 - dd)
            return (tip - target).length * arm.scale[0] + 5 * pen, (tip - target).length * arm.scale[0], pen, q

        best = None
        st = math.radians(10)
        rng = range(-9, 10)
        for i in rng:
            for j in rng:
                for k in rng:
                    rv = Vector((i * st, j * st, k * st))
                    if rv.length > math.radians(95):
                        continue
                    c = cost_of(rv)
                    if best is None or c[0] < best[0][0]:
                        best = (c, rv)
        # 細かく（2.5° おき）
        rv0 = best[1]
        for i in range(-4, 5):
            for j in range(-4, 5):
                for k in range(-4, 5):
                    rv = rv0 + Vector((i, j, k)) * math.radians(2.5)
                    c = cost_of(rv)
                    if c[0] < best[0][0]:
                        best = (c, rv)
        pb1.rotation_quaternion = best[0][3]
        info[side + "_thumb1_deg"] = {"angle": round(math.degrees(best[1].length), 1),
                                      "axis_armature": [round(v, 3) for v in best[1].normalized()],
                                      "tip_to_target_cm": round(best[0][1] * 100, 2), "penalty_cm": round(best[0][2] * 100, 2)}
    bpy.context.view_layer.update()
    info["curl_deg"] = CURL; info["thumb_deg"] = THUMB
    return info


def hand_overlaps(body, dom, names, co):
    """手（手首から先）の三角形どうしの交わり（頂点を共有しない組）の数。"""
    hand_ids = {i for i, n in enumerate(names) if "Hand" in n}
    me = body.data
    tris = np.array([tuple(p.vertices) for p in me.polygons])
    sel = np.array([all(dom[v] in hand_ids for v in t) for t in tris])
    idx = np.nonzero(sel)[0]
    vs = [Vector(c) for c in co]
    polys = [tuple(tris[i]) for i in idx]
    bvh = BVHTree.FromPolygons(vs, polys, all_triangles=True)
    pairs = bvh.overlap(bvh)
    n = 0
    for a, b in pairs:
        if a >= b:
            continue
        if set(polys[a]) & set(polys[b]):
            continue
        n += 1
    return n, len(idx)


# ---------------------------------------------------------------- 走りの数字
def run_numbers(arm, body, act, dom, names, times):
    """times（コマの番号）ごとに、腰の位置・足のいちばん下・頭の上・体の傾きを読む。"""
    grp = lambda keys: np.isin(dom, [i for i, n in enumerate(names) if any(n.endswith(k) for k in keys)])
    lfoot = grp(("LeftFoot", "LeftToeBase")); rfoot = grp(("RightFoot", "RightToeBase"))
    head = grp(("Head", "HeadTop_End"))
    rows = []
    for f in times:
        set_frame(f)
        co = world_verts(body)
        Mw = arm.matrix_world
        hips = Mw @ arm.pose.bones["mixamorig:Hips"].head
        neck = Mw @ arm.pose.bones["mixamorig:Neck"].head
        v = neck - hips
        lean = math.degrees(math.atan2(-v.y, v.z))   # 前（−Y）へ倒れると正
        rows.append({"frame": round(f, 3), "hips": [round(c, 4) for c in hips],
                     "lfoot_min": round(float(co[lfoot, 2].min()), 4), "rfoot_min": round(float(co[rfoot, 2].min()), 4),
                     "head_top": round(float(co[head, 2].max()), 4), "top": round(float(co[:, 2].max()), 4),
                     "lean_deg": round(lean, 2), "min_z": round(float(co[:, 2].min()), 4)})
    return rows


def pose_quats(arm, f):
    set_frame(f)
    return {pb.name: pb.matrix.to_quaternion() for pb in arm.pose.bones}


def body_measures(arm, body):
    """休みの姿勢（大きさを合わせたあと）の体つき（ドット）。2026-12-13 足した。
    頭の高さ＝頭の上〜あごの下（体の中心の縦の切り口で、前の端が後ろへいちばん大きく下がる所＝あごの下）、
    肩の幅＝左右の腕の付け根の骨（mixamorig:LeftArm・RightArm）の間、脚の長さ＝股の付け根の骨（UpLeg）の高さ〜足の裏。"""
    arm.data.pose_position = 'REST'; bpy.context.view_layer.update()
    co = world_verts(body)
    Mw = arm.matrix_world
    bh = lambda n: Mw @ arm.data.bones["mixamorig:" + n].head_local
    top = float(co[:, 2].max()); bot = float(co[:, 2].min())
    neck_z = bh("Neck").z; head_z = bh("Head").z
    sl = np.abs(co[:, 0]) < 0.015
    step = 0.005
    zs = np.arange(neck_z, head_z + 0.06, step)
    front = []
    for z in zs:
        m = sl & (co[:, 2] >= z) & (co[:, 2] < z + step)
        front.append(float(co[m, 1].min()) if m.any() else np.nan)   # 前＝−Y
    front = np.array(front)
    jump = front[:-1] - front[1:]          # 下の段が、上の段より後ろへ下がった量
    jump = np.where(np.isnan(jump), -1, jump)
    i = int(np.argmax(jump))
    chin = float(zs[i + 1])                # あごの下（上の段の下の端）
    sh = (bh("LeftArm") - bh("RightArm")).length
    leg = (bh("LeftUpLeg").z + bh("RightUpLeg").z) / 2 - bot
    arm.data.pose_position = 'POSE'; bpy.context.view_layer.update()
    d = lambda m: round(m * PX_PER_M, 1)
    return {"height_dots": d(top - bot), "head_dots": d(top - chin), "head_ratio": round((top - bot) / (top - chin), 2),
            "chin_z_m": round(chin, 4), "chin_step_back_cm": round(float(jump[i]) * 100, 2),
            "shoulder_joint_dots": d(sh), "leg_dots": d(leg), "body_width_dots": d(float(co[:, 0].max() - co[:, 0].min()))}


CLEAR_PAIRS = [("arm_L", "core"), ("arm_R", "core"), ("leg_L", "leg_R"), ("low_L", "core"), ("low_R", "core")]
CLEAR_GROUPS = {"arm_L": ("Left_farm", "Left_hand"), "arm_R": ("Right_farm", "Right_hand"), "core": ("head", "torso"),
                "leg_L": ("Left_thigh", "Left_shin", "Left_foot"), "leg_R": ("Right_thigh", "Right_shin", "Right_foot"),
                "low_L": ("Left_shin", "Left_foot"), "low_R": ("Right_shin", "Right_foot")}


def vertex_parts(dom, names):
    """頂点ごとの部位の番号（part_attribute と同じ対応）。"""
    bone2part = {}
    for n, keys in PARTS:
        for k in keys:
            bone2part["mixamorig:" + k] = PART_ID[n]
    for nm in names:
        if nm not in bone2part:
            for f in FINGERS:
                if ("Hand" + f) in nm:
                    bone2part[nm] = PART_ID[("Left" if "Left" in nm else "Right") + "_hand"]
    return np.array([bone2part.get(names[d], 0) if d >= 0 else 0 for d in dom], dtype=np.int32)


def clearances(arm, body, dom, names, frames):
    """2026-12-13：動きが当たる所。組ごと・コマごとに、A（前腕と手／脚／すね・足）と B（頭と胴〔腰を含む〕／反対の脚）の近さ（cm）。
    A と B の三角形が交わらないときは、A の頂点から B の面までの いちばん近い距離（正）。
    交わるときは めり込み（負）：交わる A の三角形の頂点から、B の面の内側（いちばん近い面の裏の側）にある A の頂点をたどり、
    いちばん深い所の距離に − を付ける。B は一部だけの形（開いた面）なので、遠くの点の表裏は使わない（たどるのは 15cm まで）。"""
    me = body.data
    tris = np.array([tuple(p.vertices) for p in me.polygons])
    vp = vertex_parts(dom, names)
    gid = {g: np.isin(vp, [PART_ID[p] for p in ps]) for g, ps in CLEAR_GROUPS.items()}
    tri_in = {g: np.nonzero(m[tris].all(1))[0] for g, m in gid.items()}
    adj = [[] for _ in range(len(me.vertices))]
    for e in me.edges:
        i, j = e.vertices
        adj[i].append(j); adj[j].append(i)
    inv = {i: n for n, i in PART_ID.items()}
    out = {}
    def one(co):
        res = {}
        vs = [Vector(c) for c in co]
        trees = {g: BVHTree.FromPolygons(vs, [tuple(t) for t in tris[tri_in[g]]], all_triangles=True)
                 for g in set(x for p in CLEAR_PAIRS for x in p)}
        for a, b in CLEAR_PAIRS:
            ta, tb = trees[a], trees[b]
            pairs = ta.overlap(tb)
            best = (1e9, None, None, None)
            for vi in np.nonzero(gid[a])[0]:
                loc, nrm, idx, dist = tb.find_nearest(vs[vi])
                if loc is not None and dist < best[0]:
                    best = (dist, int(vp[vi]), int(np.bincount(vp[tris[tri_in[b][idx]]]).argmax()), round(float(vs[vi].z), 3))
            r = {"min_cm": round(best[0] * 100, 2), "a_part": inv.get(best[1]), "b_part": inv.get(best[2]), "z_m": best[3],
                 "crossing_tri_pairs": len(pairs)}
            if pairs:
                def sd(vi):
                    loc, nrm, idx, dist = tb.find_nearest(vs[vi])
                    return (dist if (vs[vi] - loc).dot(nrm) >= 0 else -dist), idx
                seeds = set(int(v) for ia, _ in pairs for v in tris[tri_in[a][ia]])
                inside = {}; stack = []
                for v in seeds:
                    d_, ix = sd(v)
                    if d_ < 0:
                        inside[v] = (d_, ix); stack.append(v)
                while stack:
                    v = stack.pop()
                    for w in adj[v]:
                        if w in inside or not gid[a][w]:
                            continue
                        d_, ix = sd(w)
                        if -0.15 < d_ < 0:
                            inside[w] = (d_, ix); stack.append(w)
                if inside:
                    vd = min(inside, key=lambda v: inside[v][0])
                    d_, ix = inside[vd]
                    r.update({"min_cm": round(d_ * 100, 2), "a_part": inv.get(int(vp[vd])),
                              "b_part": inv.get(int(np.bincount(vp[tris[tri_in[b][ix]]]).argmax())), "z_m": round(float(vs[vd].z), 3),
                              "inside_verts": len(inside)})
                else:
                    r["min_cm"] = 0.0
            res[a + "|" + b] = r
        return res
    arm.data.pose_position = 'REST'; bpy.context.view_layer.update()
    out["rest"] = one(world_verts(body))
    arm.data.pose_position = 'POSE'; bpy.context.view_layer.update()
    for fi, f in enumerate(frames):
        set_frame(f)
        out[fi] = one(world_verts(body))
    summ = {}
    for a, b in CLEAR_PAIRS:
        k = a + "|" + b
        vals = [(out[fi][k]["min_cm"], fi) for fi in range(len(frames))]
        mn = min(vals)
        summ[k] = {"rest_cm": out["rest"][k]["min_cm"], "min_cm": mn[0], "min_cell": mn[1] + 1,
                   "min_where": [out[mn[1]][k]["a_part"], out[mn[1]][k]["b_part"], out[mn[1]][k]["z_m"]],
                   "inside_cells": [fi + 1 for fi in range(len(frames)) if out[fi][k]["crossing_tri_pairs"] > 0],
                   "per_cell_cm": [out[fi][k]["min_cm"] for fi in range(len(frames))],
                   "per_cell_where": [[out[fi][k]["a_part"], out[fi][k]["b_part"], out[fi][k]["z_m"]] for fi in range(len(frames))]}
    return summ, out


def contact_summary(rows, times, fps, lift):
    """接地（その足のいちばん下が、その足のいちばん低い所から 1cm 以内）の時間と、地面（両足でいちばん低い所）からの高さ（cm）。"""
    res = {}
    for side, key in (("left", "lfoot_min"), ("right", "rfoot_min")):
        z = np.array([r[key] for r in rows]) - lift
        on = z < z.min() + 0.01
        spans = []; s0 = None
        for i, t in enumerate(times):
            if on[i] and s0 is None:
                s0 = t
            if (not on[i] or i == len(times) - 1) and s0 is not None:
                spans.append([round(s0 / fps, 3), round((t if on[i] else times[i - 1]) / fps, 3)]); s0 = None
        res[side] = {"contact_seconds": spans, "min_during_contact_cm": round(float(z[on].min()) * 100, 2) if on.any() else None,
                     "max_during_contact_cm": round(float(z[on].max()) * 100, 2) if on.any() else None}
    return res


def stage_a():
    arm, body, act, base = load()
    dom, names = dominant_bone(body)
    # 大きさ：休みの姿勢の背の高さ（足元〜髪の上）を 1.75m に
    co = rest_height(arm, body)
    h0 = float(co[:, 2].max() - co[:, 2].min())
    R["rest"] = {"height_m": round(h0, 4), "min_z": round(float(co[:, 2].min()), 4), "max_z": round(float(co[:, 2].max()), 4),
                 "x": [round(float(co[:, 0].min()), 3), round(float(co[:, 0].max()), 3)], "y": [round(float(co[:, 1].min()), 3), round(float(co[:, 1].max()), 3)]}
    body_dots = HEIGHT_DOTS - 2 * OUTLINE           # 輪郭の線を外に1ドット描くので、体は 110ドット（塊B と同じ）
    s = body_dots / PX_PER_M / h0
    arm.scale = (s, s, s)
    bpy.context.view_layer.update()
    R["scale"] = round(s, 5); R["body_dots"] = body_dots; R["body_m"] = round(body_dots / PX_PER_M, 5)
    L.log("休みの背の高さ %.4f m → 倍率 %.4f（体 %d ドット ＝ %.4f m、輪郭の線を入れて %d ドット）" % (h0, s, body_dots, body_dots / PX_PER_M, HEIGHT_DOTS))
    times = key_times(act)
    R["keys"] = {"count": len(times), "first": times[0], "last": times[-1], "seconds": round((times[-1] - times[0]) / R["fps"], 4)}
    # 1回りのつながり：最初と最後の鍵の、骨の向きの差
    q0 = pose_quats(arm, times[0]); q1 = pose_quats(arm, times[-1]); q2 = pose_quats(arm, times[-2])
    ang = lambda a, b: (lambda d: min(d, 360.0 - d))(math.degrees(a.rotation_difference(b).angle))   # 2026-12-13：360°の回り込みを直す（1人目の値は同じ）
    diffs = sorted(((ang(q0[k], q1[k]), k) for k in q0), reverse=True)
    step = sorted(((ang(q2[k], q1[k]), k) for k in q0), reverse=True)
    R["loop"] = {"first_vs_last_max_deg": round(diffs[0][0], 3), "max_bone": diffs[0][1],
                 "first_vs_last_mean_deg": round(float(np.mean([d for d, _ in diffs])), 3),
                 "last_step_max_deg": round(step[0][0], 2), "last_step_bone": step[0][1]}
    # 2026-12-13：指を除いた差と、となりの鍵の間の差（指を除く。最大の骨）の中央値
    isf = lambda k: any(("Hand%s" % f) in k for f in FINGERS)
    nf = [(d, k) for d, k in diffs if not isf(k)]
    qs = [pose_quats(arm, t) for t in times]
    stp = [max(ang(qs[i][k], qs[i + 1][k]) for k in qs[i] if not isf(k)) for i in range(len(times) - 1)]
    R["loop"].update({"no_fingers_max_deg": round(nf[0][0], 3), "no_fingers_max_bone": nf[0][1],
                      "no_fingers_mean_deg": round(float(np.mean([d for d, _ in nf])), 3),
                      "steps_no_fingers_median_deg": round(float(np.median(stp)), 2), "steps_no_fingers_max_deg": round(float(max(stp)), 2)})
    # 前へ進むか（直す前）
    rows0 = run_numbers(arm, body, act, dom, names, [times[0], times[-1]])
    R["root_motion_before"] = {"hips_first": rows0[0]["hips"], "hips_last": rows0[1]["hips"]}
    # 握る前の手の交わり（休みの姿勢）
    arm.data.pose_position = 'REST'; bpy.context.view_layer.update()
    n_rest, n_hand = hand_overlaps(body, dom, names, world_verts(body))
    arm.data.pose_position = 'POSE'; bpy.context.view_layer.update()
    R["grip"] = grip(arm, act)
    set_frame(times[0])
    n_grip, _ = hand_overlaps(body, dom, names, world_verts(body))
    R["grip"]["hand_tris"] = n_hand
    R["grip"]["hand_overlaps_rest_open"] = n_rest
    R["grip"]["hand_overlaps_gripped_f0"] = n_grip
    # 全部の鍵で数字を読む
    rows = run_numbers(arm, body, act, dom, names, times)
    R["rows"] = rows
    hips = np.array([r["hips"] for r in rows])
    R["hips_range_m"] = {"x": round(float(np.ptp(hips[:, 0])), 4), "y": round(float(np.ptp(hips[:, 1])), 4), "z": round(float(np.ptp(hips[:, 2])), 4)}
    lf = np.array([r["lfoot_min"] for r in rows]); rf = np.array([r["rfoot_min"] for r in rows])
    R["feet"] = {"left_min_cm": round(float(lf.min()) * 100, 2), "right_min_cm": round(float(rf.min()) * 100, 2)}
    ht = np.array([r["head_top"] for r in rows])
    R["head_top_range_cm"] = round(float(np.ptp(ht)) * 100, 2)
    ln = np.array([r["lean_deg"] for r in rows])
    R["lean_deg"] = {"mean": round(float(ln.mean()), 2), "min": round(float(ln.min()), 2), "max": round(float(ln.max()), 2)}
    # 2026-12-13 足した：体つき、接地の時間、10コマでの足の浮き・もぐり、動きが当たる所
    R["body"] = body_measures(arm, body)
    lift = min(min(r["lfoot_min"], r["rfoot_min"]) for r in rows)
    R["contact"] = contact_summary(rows, times, R["fps"], lift)
    frames, T = cell_frames(times)
    crow = run_numbers(arm, body, act, dom, names, frames)
    R["cells_after_lift"] = {"lift_cm": round(lift * 100, 2), "frames": [round(f, 3) for f in frames],
                             "foot_min_cm": [round((min(r["lfoot_min"], r["rfoot_min"]) - lift) * 100, 2) for r in crow],
                             "head_top_range_cm": round(float(np.ptp([r["head_top"] for r in crow])) * 100, 2)}
    R["clearance"], R["clearance_cells"] = clearances(arm, body, dom, names, frames)
    if STAGE == "A" and WORK:
        preview(arm, body, base, times)
    write()


# ---------------------------------------------------------------- 撮る（Cycles、放射だけ）
def cam_setup(direction, res, ortho=2.0, center_z=1.0, target=(0.0, 0.0)):
    sc = bpy.context.scene
    cam = bpy.data.objects.get("PCL_Cam")
    if cam is None:
        cd = bpy.data.cameras.new("PCL_Cam"); cam = bpy.data.objects.new("PCL_Cam", cd)
        sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = ortho
    cam.data.clip_start = 0.01; cam.data.clip_end = 100.0
    D = 20.0
    tx, ty = target
    # 人物の前＝−Y、人物の左手＝+X。右向きの絵＝カメラが人物の右手の側（−X）
    if direction == "right":
        cam.location = (tx - D, ty, center_z); cam.rotation_euler = (math.pi / 2, 0, -math.pi / 2)
    elif direction == "left":
        cam.location = (tx + D, ty, center_z); cam.rotation_euler = (math.pi / 2, 0, math.pi / 2)
    elif direction == "front":
        cam.location = (tx, ty - D, center_z); cam.rotation_euler = (math.pi / 2, 0, 0)
    elif direction == "back":
        cam.location = (tx, ty + D, center_z); cam.rotation_euler = (math.pi / 2, 0, math.pi)
    sc.render.resolution_x = res; sc.render.resolution_y = res; sc.render.resolution_percentage = 100
    return cam


def render_setup(raw=False):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 1
    sc.cycles.use_adaptive_sampling = False
    sc.cycles.use_denoising = False
    sc.cycles.pixel_filter_type = 'BOX'
    sc.cycles.filter_width = 0.01
    sc.cycles.max_bounces = 0
    sc.render.film_transparent = True
    sc.view_settings.view_transform = 'Raw' if raw else 'Standard'
    sc.view_settings.look = 'None'
    sc.view_settings.exposure = 0.0; sc.view_settings.gamma = 1.0
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGBA'
    sc.render.image_settings.color_depth = '8'
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[1].default_value = 0.0


def set_material(body, kind, base=None):
    mat = body.data.materials[0]
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission"); em.inputs["Strength"].default_value = 1.0
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    if kind == "COL":
        tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = base; tex.interpolation = 'Linear'
        nt.links.new(tex.outputs["Color"], em.inputs["Color"])
    elif kind == "PART":
        at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = "pcl_part"
        nt.links.new(at.outputs["Color"], em.inputs["Color"])
    elif kind == "NRM":
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        vt = nt.nodes.new("ShaderNodeVectorTransform"); vt.vector_type = 'NORMAL'; vt.convert_from = 'WORLD'; vt.convert_to = 'CAMERA'
        nt.links.new(geo.outputs["Normal"], vt.inputs[0])
        ma = nt.nodes.new("ShaderNodeVectorMath"); ma.operation = 'MULTIPLY_ADD'
        ma.inputs[1].default_value = (0.5, 0.5, 0.5); ma.inputs[2].default_value = (0.5, 0.5, 0.5)
        nt.links.new(vt.outputs[0], ma.inputs[0])
        nt.links.new(ma.outputs[0], em.inputs["Color"])
    elif kind == "DEP":
        cd = nt.nodes.new("ShaderNodeCameraData")
        mr = nt.nodes.new("ShaderNodeMapRange")
        mr.inputs["From Min"].default_value = 18.5; mr.inputs["From Max"].default_value = 21.5
        nt.links.new(cd.outputs["View Z Depth"], mr.inputs["Value"])
        nt.links.new(mr.outputs["Result"], em.inputs["Color"])


def render_to(path):
    sc = bpy.context.scene
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def preview(arm, body, base, times):
    """確かめ用（作業フォルダ）：休み・走りの数コマの全身、手の寄り。"""
    os.makedirs(WORK, exist_ok=True)
    render_setup()
    set_material(body, "COL", base)
    f_mid = times[len(times) // 4]
    for d in ("right", "front"):
        cam_setup(d, 512)
        for f in (times[0], f_mid):
            set_frame(f)
            render_to(os.path.join(WORK, "A_%s_f%05.2f.png" % (d, f)))
    # 手の寄り（右手。右向きと前から）
    set_frame(f_mid)
    hand = arm.matrix_world @ arm.pose.bones["mixamorig:RightHand"].tail
    for d in ("right", "front", "back"):
        c = cam_setup(d, 512, ortho=0.25, center_z=hand.z, target=(hand.x, hand.y))
        render_to(os.path.join(WORK, "A_hand_%s.png" % d))
    # 2026-12-13：顔の寄り（休みの姿勢。幅 0.5m＝512画素）。目と口の位置を読むため
    arm.data.pose_position = 'REST'; bpy.context.view_layer.update()
    hz = (arm.matrix_world @ arm.data.bones["mixamorig:Head"].head_local).z + 0.12
    for d in ("front", "right"):
        cam_setup(d, 512, ortho=0.5, center_z=hz)
        render_to(os.path.join(WORK, "A_head_%s_rest.png" % d))
    R["head_preview"] = {"center_z": round(hz, 4), "ortho_m": 0.5, "px": 512}
    arm.data.pose_position = 'POSE'; bpy.context.view_layer.update()



# ---------------------------------------------------------------- 塊B：コマを撮って、ドット絵に直す
DIRS = ["front", "back", "left", "right"]   # 絵の中の並び（PersonBillboard の 前・後ろ・左向き・右向き）
SUB = 8                                     # 1ドットを 8×8 で撮る
PASSES = ("COL", "PART", "NRM", "DEP")
PARTS = [("head", ("Head", "Neck", "HeadTop_End")),
         ("torso", ("Hips", "Spine", "Spine1", "Spine2", "LeftShoulder", "RightShoulder"))]
for _s in ("Left", "Right"):
    PARTS += [(_s + "_uarm", (_s + "Arm",)), (_s + "_farm", (_s + "ForeArm",)), (_s + "_hand", (_s + "Hand",)),
              (_s + "_thigh", (_s + "UpLeg",)), (_s + "_shin", (_s + "Leg",)), (_s + "_foot", (_s + "Foot", _s + "ToeBase"))]
PART_ID = {n: i + 1 for i, (n, _) in enumerate(PARTS)}   # 0＝何もない


def part_attribute(body, dom, names):
    """頂点ごとに、いちばん重い骨の部位の番号（色の属性 pcl_part の赤＝番号÷16）。"""
    me = body.data
    bone2part = {}
    for n, keys in PARTS:
        for k in keys:
            bone2part["mixamorig:" + k] = PART_ID[n]
    for i, nm in enumerate(names):
        if nm not in bone2part:
            for f in FINGERS:
                if ("Hand" + f) in nm:
                    bone2part[nm] = PART_ID[("Left" if "Left" in nm else "Right") + "_hand"]
    pid = np.array([bone2part.get(names[d], 0) if d >= 0 else 0 for d in dom], dtype=np.float32)
    if "pcl_part" in me.color_attributes:
        me.color_attributes.remove(me.color_attributes["pcl_part"])
    at = me.color_attributes.new("pcl_part", 'FLOAT_COLOR', 'POINT')
    col = np.zeros((len(pid), 4), dtype=np.float32); col[:, 0] = pid / 16.0; col[:, 3] = 1
    at.data.foreach_set("color", col.ravel())
    return {n: int((pid == i).sum()) for n, i in PART_ID.items()}


def cell_frames(times):
    T = times[-1] - times[0]
    return [times[0] + T * i / NFRAMES for i in range(NFRAMES)], T


def render_all(arm, body, base, frames, ground_dots):
    """4つの向き×10コマ×4つの絵（色・部位・面の向き・奥行き）。1コマ 1024×1024（1ドット＝8×8）。"""
    out = os.path.join(WORK, "B")
    os.makedirs(out, exist_ok=True)
    reuse = A.get("reuse", "0") == "1"
    n = 0; t0 = time.time()
    for kind in PASSES:
        render_setup(raw=(kind != "COL"))
        set_material(body, kind, base)
        for di, d in enumerate(DIRS):
            cam_setup(d, CELL * SUB, ortho=CELL / PX_PER_M, center_z=CELL / PX_PER_M / 2 - ground_dots / PX_PER_M)
            for fi, f in enumerate(frames):
                path = os.path.join(out, "%s_%02d_%s.png" % (d, fi, kind))
                if reuse and os.path.exists(path):
                    continue
                set_frame(f)
                render_to(path)
                n += 1
    return n, time.time() - t0


def down(passes):
    """1024×1024 の撮った物を 128×128 のドットへ（1ドット＝8×8）。部位は多数決、色・向き・奥行きは多い部位の点だけの平均。"""
    col = passes["COL"]; H = CELL
    a = col[..., 3] > 0.5
    pid = np.rint(passes["PART"][..., 0] * 16).astype(np.int32); pid[~a] = 0
    rs = lambda x: x.reshape(H, SUB, H, SUB, *x.shape[2:])
    A_ = rs(a); P_ = rs(pid)
    cov = A_.mean(axis=(1, 3))
    hist = np.stack([(P_ == k).sum(axis=(1, 3)) for k in range(len(PARTS) + 1)], -1)
    hist[..., 0] = -1
    part = hist.argmax(-1)
    sel = (P_ == part[:, None, :, None]) & A_
    w = sel.sum(axis=(1, 3)).astype(np.float32)
    lin = L.srgb_to_lin(col[..., :3])
    def avg(x, msk):
        X = rs(x); m = msk[..., None].astype(np.float32) if X.ndim == 5 else msk.astype(np.float32)
        return (X * m).sum(axis=(1, 3)) / np.maximum(msk.sum(axis=(1, 3)), 1)[..., None] if X.ndim == 5 else (X * m).sum(axis=(1, 3)) / np.maximum(msk.sum(axis=(1, 3)), 1)
    col_part = L.lin_to_srgb(avg(lin, sel))
    col_all = L.lin_to_srgb(avg(lin, A_))
    nrm = avg(passes["NRM"][..., :3] * 2 - 1, sel)
    dep = avg(passes["DEP"][..., 0], sel)
    opaque = cov >= 0.5
    part[~opaque] = 0
    return {"cov": cov, "opaque": opaque, "part": part, "col": col_part, "col_all": col_all, "nrm": nrm, "dep": dep}


def load_passes(d, fi):
    return {k: L.load_png(os.path.join(WORK, "B", "%s_%02d_%s.png" % (d, fi, k))) for k in PASSES}


def hsv_arr(rgb):
    mx = rgb.max(-1); mn = rgb.min(-1); dlt = mx - mn
    h = np.zeros_like(mx)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    m = dlt > 1e-6
    hr = (mx == r) & m; hg = (mx == g) & m & ~hr; hb = m & ~hr & ~hg
    h[hr] = ((g - b)[hr] / dlt[hr]) % 6
    h[hg] = (b - r)[hg] / dlt[hg] + 2
    h[hb] = (r - g)[hb] / dlt[hb] + 4
    return h * 60, np.where(mx > 1e-6, dlt / np.maximum(mx, 1e-6), 0), mx


def luma(rgb):
    return rgb[..., 0] * 0.299 + rgb[..., 1] * 0.587 + rgb[..., 2] * 0.114


def stage_b():
    assert WORK, "--work が要る"
    arm, body, act, base = load()
    dom, names = dominant_bone(body)
    co = rest_height(arm, body)
    h0 = float(co[:, 2].max() - co[:, 2].min())
    body_dots = HEIGHT_DOTS - 2 * OUTLINE           # 輪郭の線を外に1ドット描くので、体は 110ドット
    s = body_dots / PX_PER_M / h0
    arm.scale = (s, s, s); bpy.context.view_layer.update()
    R["scale"] = round(s, 5); R["body_dots"] = body_dots
    R["grip"] = grip(arm, act)
    times = key_times(act)
    frames, T = cell_frames(times)
    R["cycle_frames"] = round(T, 4); R["cell_frames"] = [round(f, 3) for f in frames]
    R["cell_seconds"] = round(T / R["fps"] / NFRAMES, 5)
    # 足の浮き：全部の鍵で、足のいちばん下の最小を 0 に（一定の量だけ下げる）
    rows0 = run_numbers(arm, body, act, dom, names, times)
    lift = min(min(r["lfoot_min"], r["rfoot_min"]) for r in rows0)
    arm.location.z = -lift; bpy.context.view_layer.update()
    R["foot_lift_removed_cm"] = round(lift * 100, 2)
    rows = run_numbers(arm, body, act, dom, names, frames)
    R["cell_rows"] = rows
    # 手先・足先の位置（コマの間の飛び）
    R["parts_verts"] = part_attribute(body, dom, names)
    ends_ = {}
    for fi, f in enumerate(frames + [times[-1]]):
        set_frame(f)
        Mw = arm.matrix_world
        ends_[fi] = {k: list(Mw @ arm.pose.bones["mixamorig:" + k].tail) for k in ("LeftHand", "RightHand", "LeftToeBase", "RightToeBase")}
        for k in ("LeftHand", "RightHand"):
            ends_[fi][k] = list(Mw @ arm.pose.bones["mixamorig:%sHandMiddle1" % k[:-4]].head)
        for k in ("LeftToeBase", "RightToeBase"):
            ends_[fi][k] = list(Mw @ arm.pose.bones["mixamorig:" + k].head)
    R["ends"] = ends_
    if A.get("render", "1") == "1":
        n, sec = render_all(arm, body, base, frames, OUTLINE)
        R["renders"] = {"count": n, "seconds": round(sec, 1)}
        L.log("撮った %d 枚（%.1f 秒）" % (n, sec))
    face_points(arm, frames, body)
    process()
    write()


OUTLINE = 1   # 輪郭の線（外へ1ドット）



def sheet(cells_rgba):
    """40コマ（前・後ろ・左向き・右向き×10）を横1列に。行は下から。"""
    out = np.zeros((CELL, CELL * len(cells_rgba), 4), dtype=np.float32)
    for i, c in enumerate(cells_rgba):
        out[:, i * CELL:(i + 1) * CELL] = c
    return out


def enlarge(rgba, k, bg=(0.78, 0.78, 0.78)):
    big = np.repeat(np.repeat(rgba, k, 0), k, 1)
    a = big[..., 3:4]
    return big[..., :3] * a + np.array(bg, dtype=np.float32) * (1 - a)


def process():
    D = {}
    for d in DIRS:
        for fi in range(NFRAMES):
            D[(d, fi)] = down(load_passes(d, fi))
    # 3Dそのまま：覆った点の平均の色。足元を下の行へ（撮るときは 1ドット上げてある）
    raw = []
    for d in DIRS:
        for fi in range(NFRAMES):
            x = D[(d, fi)]
            c = np.zeros((CELL, CELL, 4), dtype=np.float32)
            c[..., :3] = x["col_all"]; c[..., 3] = x["opaque"]
            c[:-OUTLINE] = c[OUTLINE:]; c[-OUTLINE:] = 0
            raw.append(c)
    texdir = os.path.abspath(A["tex"]) if A.get("tex") else None   # Blender の画像の保存は、相対パスでは書かれない
    if texdir and SAVE_RAW:
        sh = sheet(raw)
        L.save_png(os.path.join(texdir, OUTNAME + "_raw.png"), sh[..., :3], sh[..., 3])
    # 部位ごとの色（確かめ）
    stats = {}
    allp = np.concatenate([D[k]["part"].ravel() for k in D]); allc = np.concatenate([D[k]["col"].reshape(-1, 3) for k in D])
    hh, ss, vv = hsv_arr(allc)
    for n, i in PART_ID.items():
        m = allp == i
        if m.sum() == 0:
            continue
        stats[n] = {"dots": int(m.sum()), "h": np.percentile(hh[m], [10, 50, 90]).round().tolist(),
                    "s": np.percentile(ss[m], [10, 50, 90]).round(2).tolist(), "v": np.percentile(vv[m], [10, 50, 90]).round(2).tolist()}
    R["part_colour_stats"] = stats
    D_ = D
    pix = pixel_art(D_)
    if texdir:
        sh = sheet(pix)
        L.save_png(os.path.join(texdir, OUTNAME + "_pix.png"), sh[..., :3], sh[..., 3])
    # 確かめ用：右向きの 10コマ（上：そのまま、下：ドット絵）4倍
    rr = np.concatenate([np.concatenate(raw[30:40], 1), np.concatenate(pix[30:40], 1)], 0)
    big = enlarge(rr[::-1][::-1], 4)
    L.save_png(os.path.join(WORK, "B_right_check.png"), big)
    fr = np.concatenate([np.concatenate(raw[0:10], 1), np.concatenate(pix[0:10], 1)], 0)
    L.save_png(os.path.join(WORK, "B_front_check.png"), enlarge(fr, 3))
    np.save(os.path.join(WORK, "B_raw.npy"), np.stack(raw)); np.save(os.path.join(WORK, "B_pix.npy"), np.stack(pix))
    checks(D, raw, pix)


# 目と口（休みの姿勢、元の大きさの骨組みの空間。前と横の寄りの絵から読んだ位置）
FACE_PTS = {"eyeR": (-0.036, -0.055, 1.762), "eyeL": (0.036, -0.055, 1.762), "mouth": (0.0, -0.072, 1.697)}
FACE = {}          # (向き, コマ) → [(名前, 列, 行, 奥行き)]
ROLE_K = {"SKIN": 4, "HAIR": 3, "WHITE": 3, "BLUE": 4, "SHOE": 3}
ROLES = list(ROLE_K)
OUT_RGB = np.array([44, 28, 26], dtype=np.float32) / 255.0     # 今の人物の輪郭の色（いちばん多い色）
FAR = 0.82         # 真横の向きで、遠い側の手足を 1段暗く
SHADE = 0.90       # 下を向いた面（光＝上と手前から）を 1段暗く
HAIR_HI = 0.12     # 髪の、上を向いた所の明るさの足し算
COMPRESS = 0.4     # 絵に入った明暗を弱める（役割の中央値からのずれ ×0.4）
LINE_DEP = 0.06    # 内側の線：となりのドットと、部位が違い、奥行きが 6cm 以上離れる所（遠いほうのドットに描く）

# 2026-12-13 キャラ2人目（アニメ調）：役割と色の数（指示）。肌4・髪3（灰色がかった茶）・シャツの紫4・パンツの黒3・靴3（灰・白・紫の線）・輪郭1
# 目は絵の目を使う（焼いた色から：暗い線〔まつげ・瞳の暗い所〕・瞳の茶・白目）。口は前の絵だけ、3Dの点から（顔の寄りの絵で読んだ高さ）。
if CHAR == "anime1":
    ROLE_K = {"SKIN": 4, "HAIR": 3, "PURPLE": 4, "BLACK": 3, "SHOE": 3}
    ROLES = list(ROLE_K)
    FACE_PTS = {"mouth_z": 1.614}          # 休み・元の大きさ。前の面の上（y は形から読む）
BLACK_HI = 0.06    # パンツの黒の、上を向いた所の明るさの足し算（黒に近く、掛け算の段が見えない）
EYE = {}           # (向き, コマ) → 目のドットの種類（0 なし、1 暗い線、2 瞳の茶、3 白目）


def cam_basis(d):
    # (カメラの位置, 前, 右)。cam_setup と同じ置き方（D＝20）
    if d == "right":
        return Vector((-20, 0, 0)), Vector((1, 0, 0)), Vector((0, -1, 0))
    if d == "left":
        return Vector((20, 0, 0)), Vector((-1, 0, 0)), Vector((0, 1, 0))
    if d == "front":
        return Vector((0, -20, 0)), Vector((0, 1, 0)), Vector((1, 0, 0))
    return Vector((0, 20, 0)), Vector((0, -1, 0)), Vector((-1, 0, 0))


def project(p, d):
    """世界の点 → (列, 行, 奥行き)。行は下から。地面は下から OUTLINE ドット上。"""
    c, f, r = cam_basis(d)
    col = CELL / 2 + (p - c).dot(r) * PX_PER_M
    row = p.z * PX_PER_M + OUTLINE
    return col, row, (p - c).dot(f)


def face_points(arm, frames, body=None):
    head = arm.data.bones["mixamorig:Head"]
    pts = FACE_PTS
    if CHAR == "anime1":
        # 口：体の中心（|x|<1cm）・その高さ（±0.6cm）で、いちばん前（−Y）の頂点の y（休み・元の大きさ）
        co = np.array([v.co[:] for v in body.data.vertices])
        z = FACE_PTS["mouth_z"]
        m = (np.abs(co[:, 0]) < 0.01) & (np.abs(co[:, 2] - z) < 0.006)
        pts = {"mouth": (0.0, float(co[m, 1].min()), z)}
        for nm, (ex, ez) in EYE_PTS.items():     # 目：その x・z（±0.6cm）で、いちばん前の頂点の y
            m = (np.abs(co[:, 0] - ex) < 0.006) & (np.abs(co[:, 2] - ez) < 0.006)
            pts[nm] = (ex, float(co[m, 1].min()), ez)
        R["face_points"] = {k: [round(v, 4) for v in p] for k, p in pts.items()}
    loc = {k: head.matrix_local.inverted() @ Vector(v) for k, v in pts.items()}
    for fi, f in enumerate(frames):
        set_frame(f)
        M = arm.matrix_world @ arm.pose.bones["mixamorig:Head"].matrix
        for d in DIRS:
            FACE[(d, fi)] = [(k,) + project(M @ v, d) for k, v in loc.items()]


def role_map_anime(x):
    """2人目（アニメ調）：部位と色で役割。頭は 髪・肌・目（−3。どの役割にも入れない）。"""
    part = x["part"]; col = x["col"]
    h, s_, v = hsv_arr(col)
    role = np.full(part.shape, -1, dtype=np.int32)
    op = part > 0
    P = lambda *ns: np.isin(part, [PART_ID[n] for n in ns])
    headp = P("head"); low = P("Left_shin", "Right_shin", "Left_foot", "Right_foot"); foot = P("Left_foot", "Right_foot")
    purple = (h > 235) & (h < 300) & (s_ > 0.25)
    skin = (h > 5) & (h < 45) & (s_ > 0.08) & (s_ < 0.6) & (v > 0.72)
    dark = v < 0.42
    white = (s_ < 0.12) & (v > 0.78)
    Ri = ROLES.index
    role[op & skin] = Ri("SKIN")
    role[op & purple & (role < 0)] = Ri("PURPLE")
    role[op & dark & ~low & (role < 0)] = Ri("BLACK")
    role[op & foot & ~skin] = Ri("SHOE")
    role[op & low & white] = Ri("SHOE")          # 白いくつ下
    hh = op & headp
    skin_h = skin & (v > EYE_SKIN_V)
    role[hh] = np.where(skin_h[hh], Ri("SKIN"), np.where(purple[hh], Ri("PURPLE"), Ri("HAIR")))
    x["skin_like"] = skin_h
    lsk = luma(col)[hh & skin_h]
    x["lskin"] = float(np.median(lsk)) if len(lsk) else 0.9
    eye = eye_classes(x)
    role[eye > 0] = -3
    x["eye"] = eye
    return role


EYE_SKIN_V = 0.84     # 頭の肌：明るさ 0.84 より上（髪の明るい所と分ける）
EYE_DARK = 0.80       # 前の絵の目：肌の明るさの 0.80 倍より暗いドット
SHOE_WHITE_V = 0.75   # 2人目の靴：白（明るさ >0.75・彩度 <0.15）
SHOE_PURPLE_S = 0.12  # 2人目の靴：紫の線（色み 235〜300°・彩度 >0.12）
EYE_LASH = 0.45       # そのうち、明るさ 0.45 より暗い物は暗い線
EYE_VIS = 0.05        # 横の絵の目：目の点が、そのドットの面より 5cm 以上奥なら見えない（向こう側の目）
EYE_PTS = {"eyeR": (-0.0551, 1.6843), "eyeL": (0.0551, 1.6843)}   # 2人目の目（休み・元の大きさの x, z。顔の寄りの絵で読んだ。y は形から）


def eye_classes(x):
    """2人目：絵の目（3Dの目の点のまわり）。0 なし、1 暗い線、2 瞳の茶。
    前の絵：目の点のまわり 3×3 ドットのうち、頭の部位で、肌の明るさの EYE_DARK 倍より暗いドット（焼いた色から）。
      そのうち 明るさ < EYE_LASH は暗い線、ほかは瞳の茶。
    横・後ろの絵：焼いた色では目が 1ドット未満で読めないので、1人目と同じく3Dの点に置く（上に暗い線・下に瞳の茶の 1×2）。
      前髪とつながらないように、上の暗い線の上が肌でないときは、1ドット下げる。"""
    part = x["part"]; k = x["key"]; d = k[0]
    lu = luma(x["col"]); hd = part == PART_ID["head"]
    dep = x["dep"] * 3.0 + 18.5
    e = np.zeros(part.shape, dtype=np.int32)
    dbg = []
    for nm, c_, r_, z_ in FACE.get(k, []):
        if not nm.startswith("eye"):
            continue
        cc, rr = int(math.floor(c_)), int(math.floor(r_))
        if not (1 <= cc < CELL - 1 and 1 <= rr < CELL - 2) or not hd[rr, cc]:
            continue
        if z_ > dep[rr, cc] + (0.02 if d == "front" else EYE_VIS):      # 顔の向こう側（横は、目の点が頬・前髪より奥なので 5cm まで見える）
            continue
        if d == "front":
            # 焼いた色では、目は 2×2 ドット（上の段＝まつげの線で暗い、下の段＝瞳の茶。白目は分かれて写らない）。
            # 3×3 の窓の中で、明るさの和がいちばん小さい 2×2 を目にし、上の段を暗い線、下の段を瞳にする（コマごとの形のぶれを防ぐ）
            best = None
            for r0 in (rr - 1, rr):
                for c0 in (cc - 1, cc):
                    blk = (slice(r0, r0 + 2), slice(c0, c0 + 2))
                    if not hd[blk].all():
                        continue
                    sc = float(lu[blk].sum())
                    if best is None or sc < best[0]:
                        best = (sc, r0, c0)
            if best is not None and best[0] < 4 * EYE_DARK * x["lskin"]:
                _, r0, c0 = best
                e[r0 + 1, c0:c0 + 2] = 1; e[r0, c0:c0 + 2] = 2
                src = x.setdefault("eye_src", np.zeros(part.shape, dtype=bool)); src[r0, c0:c0 + 2] = True   # 瞳の色を取るドット（前の絵だけ）
            cand = np.zeros_like(hd); cand[e > 0] = True
            if k == ("front", 0):
                dbg.append({nm: [[L_hex(x["col"][r, c]) + ("*" if cand[r, c] else "") for c in range(cc - 2, cc + 3)] for r in range(rr + 2, rr - 3, -1)],
                            "lu": [[round(float(lu[r, c]), 2) for c in range(cc - 2, cc + 3)] for r in range(rr + 2, rr - 3, -1)]})
        else:
            # 横の絵：上に暗い線・下に瞳の 1×2。前髪とつながらないように（上の暗い線の上が肌になるまで、2ドットまで下げる）、
            # 顔の前の縁（輪郭）とつながらないように（前のとなりが肌でなければ、1ドット後ろへ）
            sk = x["skin_like"]; fdir = 1 if d == "right" else -1
            top = rr + 1
            for _ in range(2):
                if sk[top + 1, cc] or part[top + 1, cc] != PART_ID["head"]:
                    break
                top -= 1; x["eye_shift"] = x.get("eye_shift", 0) + 1
            if 0 <= cc + fdir < CELL and not (sk[top, cc + fdir] and sk[top - 1, cc + fdir]):
                cc -= fdir; x["eye_back"] = x.get("eye_back", 0) + 1
            if sk[top, cc] and sk[top - 1, cc]:
                e[top, cc] = 1; e[top - 1, cc] = 2
    if dbg:
        R["eye_debug_front0"] = dbg
    return e
def eye_dots(eye, lab, d):
    """2人目：塗る目のドット（eye_classes で決めた物を、そのまま使う）。"""
    return eye

def role_map(x):
    if CHAR == "anime1":
        return role_map_anime(x)
    part = x["part"]; col = x["col"]
    h, s_, v = hsv_arr(col)
    role = np.full(part.shape, -1, dtype=np.int32)
    op = part > 0
    foot = np.isin(part, [PART_ID["Left_foot"], PART_ID["Right_foot"]])
    headp = part == PART_ID["head"]
    blue = (h > 190) & (h < 265) & (s_ > 0.3)
    skin = (h > 8) & (h < 45) & (s_ > 0.15) & (s_ < 0.65) & (v > 0.55)
    white = (s_ < 0.2) & (v > 0.55)
    dark = v < 0.45
    role[op & skin] = ROLES.index("SKIN")
    role[op & white & (role < 0)] = ROLES.index("WHITE")
    role[op & blue & (role < 0)] = ROLES.index("BLUE")
    role[op & foot & ~skin] = ROLES.index("SHOE")
    # 頭：髪（暗い・青み〔瞳〕）か肌（それ以外）だけ
    role[op & headp] = np.where((dark | blue)[op & headp], ROLES.index("HAIR"), ROLES.index("SKIN"))
    return role


def face_specks(lab, part):
    """頭の中の、髪の小さいまとまり（4ドット以下。絵の目・まゆの跡）を肌にする（目は、あとで形の位置から置く）。"""
    H, W = lab.shape; hair = ROLES.index("HAIR"); skin = ROLES.index("SKIN")
    m = (lab == hair) & (part == PART_ID["head"])
    seen = np.zeros_like(m); n = 0
    for y0, x0 in zip(*np.nonzero(m)):
        if seen[y0, x0]:
            continue
        comp = [(y0, x0)]; seen[y0, x0] = True; i = 0
        while i < len(comp):
            y, x = comp[i]; i += 1
            for dy, dx in NB4:
                yy, xx = y + dy, x + dx
                if 0 <= yy < H and 0 <= xx < W and m[yy, xx] and not seen[yy, xx]:
                    seen[yy, xx] = True; comp.append((yy, xx))
        if len(comp) <= 4:
            for (y, x) in comp:
                lab[y, x] = skin
            n += len(comp)
    return lab, n


def fill_unknown(role, col, cent):
    """どの役割にも入らないドット：色がいちばん近い役割へ。"""
    m = role == -2
    if m.any():
        d = ((col[m][:, None, :] - cent[None, :, :]) ** 2).sum(-1)
        role[m] = d.argmin(1)
    return role


def pixel_art(D):
    keys = [(d, fi) for d in DIRS for fi in range(NFRAMES)]
    RM = {}
    for k in keys:
        D[k]["key"] = k
        r = role_map(D[k]); r[(r == -1) & D[k]["opaque"]] = -2   # 2026-12-13：−3（2人目の目）は残す
        RM[k] = r
    # 役割の色の中心（決まったドットから）
    allr = np.concatenate([RM[k].ravel() for k in keys]); allc = np.concatenate([D[k]["col"].reshape(-1, 3) for k in keys])
    cent = np.stack([np.median(allc[allr == i], 0) for i in range(len(ROLES))])
    unknown = int((allr == -2).sum())
    for k in keys:
        RM[k] = fill_unknown(RM[k], D[k]["col"], cent)
    # 1ドットの役割のかけらを、となりの多数へ（役割の地図の段で）
    iso_fixed = 0; specks = 0
    for k in keys:
        lab = RM[k]; grp = np.where(lab >= 0, 0, -1)
        lab2, n = clean_isolated(lab, grp, CELL, CELL)
        RM[k] = lab2; iso_fixed += n
        RM[k], n3 = face_specks(RM[k], D[k]["part"]); specks += n3
    # 明るさ：役割の中央値からのずれを弱め、遠い手足と下向きの面を 1段暗く
    Lmed = np.array([np.median(luma(allc[allr == i])) for i in range(len(ROLES))])
    lightv = np.array([0.0, 0.6, -0.8])   # カメラの空間（Cycles）：x＝右、y＝上、z＝奥。光＝上と手前から
    LUM = {}
    for k in keys:
        d, fi = k; x = D[k]; lab = RM[k]
        lu0 = luma(x["col"])
        base = np.where(lab >= 0, Lmed[np.maximum(lab, 0)], 0)
        lu = base + COMPRESS * (lu0 - base)
        lu = np.where(lab == ROLES.index("SHOE"), lu0, lu)          # 靴は色ごとに分けるので、明暗を寄せない
        f = np.ones_like(lu)
        if d in ("left", "right"):
            far_side = "Left" if d == "right" else "Right"
            far = np.isin(x["part"], [PART_ID[far_side + p] for p in ("_uarm", "_farm", "_hand", "_thigh", "_shin", "_foot")])
            f = np.where(far, f * FAR, f)
        n = x["nrm"]; nl = n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-6)
        ndl = nl @ lightv
        f = np.where(ndl < -0.1, f * SHADE, f)
        # 髪は黒に近く、掛け算の段が見えないので、上を向いた所を足し算で明るく
        lu = np.where(lab == ROLES.index("HAIR"), lu + HAIR_HI * np.clip(ndl, 0, 1), lu)
        if "BLACK" in ROLES:   # 2人目：パンツの黒も同じく足し算
            lu = np.where(lab == ROLES.index("BLACK"), lu + BLACK_HI * np.clip(ndl, 0, 1), lu)
        LUM[k] = lu * f
    # 役割ごとに、全部のコマで共通の段（k平均。色みは役割の中央値1つ。靴だけは色ごと）
    pal = {}; lab_lvl = {}
    for i, rn in enumerate(ROLES):
        if rn == "SHOE":
            xs = []; 
            for k in keys:
                m = RM[k] == i
                c = D[k]["col"][m] * (LUM[k][m] / np.maximum(luma(D[k]["col"][m]), 1e-4))[:, None]
                xs.append(np.clip(c, 0, 1))
            X = np.concatenate(xs)
            if CHAR == "anime1":
                # 2人目：靴は 灰・白・紫の線 を色で決める（k平均では、紫のドットが少なく 灰に入った）。各色は、その組の中央値
                C0 = np.concatenate([D[k]["col"][RM[k] == i] for k in keys])
                hx, sx, vx = hsv_arr(C0)
                lb = np.zeros(len(C0), dtype=np.int64)
                lb[(vx > SHOE_WHITE_V) & (sx < 0.15)] = 1
                lb[(hx > 235) & (hx < 300) & (sx > SHOE_PURPLE_S)] = 2
                cen = np.stack([np.median(C0[lb == j], 0) if (lb == j).any() else np.zeros(3) for j in range(3)])
                R.setdefault("shoe_dots", [int((lb == j).sum()) for j in range(3)])
            else:
                lb, cen = kmeans_np(X, ROLE_K[rn])
            pal[rn] = cen
            o = 0
            for k, c in zip(keys, xs):
                lab_lvl[(k, i)] = lb[o:o + len(c)]; o += len(c)
        else:
            vals = np.concatenate([LUM[k][RM[k] == i] for k in keys])
            init = None
            if rn not in ("HAIR", "BLACK"):   # 段の始まり：明るい面・下向き・遠い手足・両方（多い順に K 個）
                init = np.array([[Lmed[i] * a] for a in (1.0, SHADE, FAR, FAR * SHADE)[:ROLE_K[rn]]])
            lb, cen = kmeans_np(vals[:, None], ROLE_K[rn], init=init)
            medc = cent[i]
            pal[rn] = np.stack([np.clip(medc * (c[0] / max(luma(medc), 1e-4)), 0, 1) for c in cen])
            o = 0
            for k in keys:
                m = RM[k] == i; nn = int(m.sum())
                lab_lvl[(k, i)] = lb[o:o + nn]; o += nn
    # 色の番号（役割×段）
    flat = []; idx = {}
    for i, rn in enumerate(ROLES):
        for j in range(len(pal[rn])):
            idx[(i, j)] = len(flat); flat.append(pal[rn][j])
    OUTI = len(flat); flat.append(OUT_RGB)
    eye_idx = {}
    if CHAR == "anime1":   # 2人目：瞳の茶（瞳のドットのうち、彩度 0.2 以上＝茶の物の、全部のコマの中央値）。暗い線は輪郭の色
        ev = np.concatenate([D[k]["eye"].ravel() for k in keys])
        if (ev == 2).any():
            _, sv, _ = hsv_arr(allc)
            es = np.concatenate([D[k].get("eye_src", np.zeros(D[k]["part"].shape, dtype=bool)).ravel() for k in keys])
            m2 = es & (sv >= 0.2)      # 前の絵の瞳の段のうち、茶（彩度 0.2 以上）の焼いた色
            eye_idx[2] = len(flat); flat.append(np.median(allc[m2 if m2.any() else ev == 2], 0))
        eye_idx[1] = OUTI
        R["eye_side_moves"] = {"down": int(sum(D[k].get("eye_shift", 0) for k in keys)), "back": int(sum(D[k].get("eye_back", 0) for k in keys))}
    flat = np.array(flat)
    hair_dark = idx[(ROLES.index("HAIR"), int(np.argmin(luma(pal["HAIR"]))))]
    skin_dark = idx[(ROLES.index("SKIN"), int(np.argmin(luma(pal["SKIN"]))))]
    out = []; st = {"unknown_dots": unknown, "role_isolated_fixed": iso_fixed, "face_specks_to_skin": specks, "isolated_fixed": 0, "small_fixed": 0,
                    "eye_dots": 0, "mouth_dots": 0, "inner_line_dots": 0, "outline_dots": 0}
    for k in keys:
        d, fi = k; x = D[k]; lab = RM[k]
        ci = np.full(lab.shape, -1, dtype=np.int32)
        for i in range(len(ROLES)):
            m = lab == i
            ci[m] = [idx[(i, int(j))] for j in lab_lvl[(k, i)]]
        # 1ドットのかけらと、2ドット以下のまとまりを、同じ役割の となりの多数へ
        grp = np.where(lab >= 0, lab, -1)
        ci, n1 = clean_isolated(ci, grp, CELL, CELL); st["isolated_fixed"] += n1
        ci, n2 = small_components(ci, grp, 2); st["small_fixed"] += n2
        # 内側の線（遠いほうのドット）
        dep = x["dep"] * 3.0 + 18.5
        line = np.zeros(lab.shape, dtype=bool)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            pn = np.roll(np.roll(x["part"], dy, 0), dx, 1); dn = np.roll(np.roll(dep, dy, 0), dx, 1)
            line |= (lab >= 0) & (pn > 0) & (pn != x["part"]) & (dep - dn > LINE_DEP)
        ci[line] = OUTI; st["inner_line_dots"] += int(line.sum())
        if eye_idx:            # 2人目：絵の目
            e = eye_dots(x["eye"], lab, d)
            for cls, ii in eye_idx.items():
                ci[e == cls] = ii
            st["eye_dots"] += int((e > 0).sum())
            st.setdefault("eye_cells_by_dir", {dd: 0 for dd in DIRS}); st["eye_cells_by_dir"][d] += int((e > 0).any())
            st.setdefault("eye_dots_by_class", [0, 0, 0])
            for cls in (1, 2, 3):
                st["eye_dots_by_class"][cls - 1] += int((e == cls).sum())
        # 目と口
        for nm, c_, r_, z_ in FACE[k]:
            if CHAR == "anime1" and nm.startswith("eye"):    # 2人目の目は eye_classes で置いた
                continue
            cc, rr = int(math.floor(c_)), int(math.floor(r_))
            if not (0 <= cc < CELL and 0 <= rr < CELL - 1):
                continue
            if x["part"][rr, cc] != PART_ID["head"] or lab[rr, cc] != ROLES.index("SKIN"):
                continue
            if z_ > dep[rr, cc] + 0.02:     # 顔の向こう側（見えない）
                continue
            if nm.startswith("eye"):
                for r2 in (rr, rr + 1):
                    if lab[r2, cc] == ROLES.index("SKIN"):
                        ci[r2, cc] = hair_dark; st["eye_dots"] += 1
            elif d == "front":
                for c2 in (cc, cc + 1) if (c_ - cc) >= 0.5 else (cc - 1, cc):
                    if 0 <= c2 < CELL and lab[rr, c2] == ROLES.index("SKIN"):
                        ci[rr, c2] = skin_dark; st["mouth_dots"] += 1
        # 輪郭の線（外へ1ドット、上下左右）
        op = ci >= 0
        nb = np.zeros_like(op)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sh = np.roll(np.roll(op, dy, 0), dx, 1)
            if dy == 1: sh[0, :] = False
            if dy == -1: sh[-1, :] = False
            if dx == 1: sh[:, 0] = False
            if dx == -1: sh[:, -1] = False
            nb |= sh
        ring = nb & ~op
        ci[ring] = OUTI; st["outline_dots"] += int(ring.sum())
        img = np.zeros((CELL, CELL, 4), dtype=np.float32)
        m = ci >= 0
        img[m, :3] = flat[ci[m]]; img[m, 3] = 1
        out.append(img)
    st["palette"] = {rn: [L_hex(c) for c in pal[rn]] for rn in ROLES}
    st["outline"] = L_hex(OUT_RGB)
    if eye_idx:
        st["eye_palette"] = {"dark_line": "輪郭と同じ " + L_hex(OUT_RGB), "iris": L_hex(flat[eye_idx[2]]) if 2 in eye_idx else None,
                             "white": L_hex(flat[eye_idx[3]]) if 3 in eye_idx else None}
    R["pixel_art"] = st
    return out


# ---- ai_pixel.py から写した（1ドットのかけら・小さいまとまりを除く。ai_pixel.py は変えない）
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



def L_hex(c):
    c = np.clip(np.round(np.asarray(c) * 255), 0, 255).astype(int)
    return "#%02X%02X%02X" % tuple(c)


def kmeans_np(x, k, it=25, init=None):
    x = np.asarray(x, dtype=np.float64)
    lum = luma(x) if x.shape[1] == 3 else x[:, 0]
    order = np.argsort(lum)
    cen = x[order[np.linspace(0, len(x) - 1, k).astype(int)]].copy() if init is None else np.array(init, dtype=np.float64)
    for _ in range(it):
        dd = ((x[:, None, :] - cen[None, :, :]) ** 2).sum(-1)
        lab = dd.argmin(1)
        for j in range(k):
            mm = lab == j
            if mm.any():
                cen[j] = x[mm].mean(0)
    used = sorted(set(lab.tolist()))
    remap = np.full(k, -1); remap[used] = np.arange(len(used))
    return remap[lab], cen[used]


def checks(D, raw, pix):
    """コマの検査（右向きを主に。4つの向きの数字も残す）。"""
    C = {}
    rows = R["cell_rows"]
    contact = [i for i, r in enumerate(rows) if min(r["lfoot_min"], r["rfoot_min"]) < 0.01]
    C["contact_cells"] = contact
    for nm, imgs in (("raw", raw), ("pix", pix)):
        per = {}
        for di, d in enumerate(DIRS):
            tops = []; bots = []
            for fi in range(NFRAMES):
                a = imgs[di * NFRAMES + fi][..., 3] > 0.5
                ys = np.nonzero(a.any(1))[0]
                tops.append(int(ys.max())); bots.append(int(ys.min()))
            hts = [t - b + 1 for t, b in zip(tops, bots)]
            per[d] = {"height": hts, "height_range": max(hts) - min(hts), "top": tops, "top_range": max(tops) - min(tops),
                      "bottom": bots, "bottom_at_contact": [bots[i] for i in contact]}
        C[nm] = per
    # つながり：手先（中指の付け根）・足先（つま先の付け根）の位置の飛び（右向き、ドット）
    E = R["ends"]
    jumps = {}
    for key in ("LeftHand", "RightHand", "LeftToeBase", "RightToeBase"):
        pts = []
        for fi in range(NFRAMES + 1):
            p = Vector(E[fi][key]); c_, r_, _ = project(p, "right"); pts.append((c_, r_))
        js = [math.hypot(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]) for i in range(NFRAMES)]
        jumps[key] = {"between": [round(j, 1) for j in js[:-1]], "wrap_10_to_1": round(js[-1], 1),
                      "others_max": round(max(js[:-1]), 1), "others_mean": round(float(np.mean(js[:-1])), 1)}
    C["jumps_right"] = jumps
    # 色の数（役割ごと）・孤立した1ドット・半透明
    allpix = np.concatenate([p.reshape(-1, 4) for p in pix])
    op = allpix[:, 3] > 0.5
    cols = np.round(allpix[op, :3] * 255).astype(int)
    C["pix_colours_total"] = int(len(np.unique(cols, axis=0)))
    C["pix_colours_by_role"] = {rn: len(v) for rn, v in R["pixel_art"]["palette"].items()}
    C["pix_colours_by_role"]["OUTLINE"] = 1
    if "eye_palette" in R["pixel_art"]:
        C["pix_colours_by_role"]["EYE"] = sum(1 for k in ("iris", "white") if R["pixel_art"]["eye_palette"][k])   # 暗い線は輪郭の色
    araw = np.concatenate([p.reshape(-1, 4) for p in raw])
    C["raw_colours_total"] = int(len(np.unique(np.round(araw[araw[:, 3] > 0.5, :3] * 255).astype(int), axis=0)))
    for nm, imgs in (("raw", raw), ("pix", pix)):
        iso = 0; semi = 0
        for p in imgs:
            key = np.round(p[..., 0] * 255) * 65536 + np.round(p[..., 1] * 255) * 256 + np.round(p[..., 2] * 255)
            a = p[..., 3] > 0.5
            key[~a] = -1
            kp = np.pad(key, 1, constant_values=-2)
            iso += int((a & (kp[:-2, 1:-1] != key) & (kp[2:, 1:-1] != key) & (kp[1:-1, :-2] != key) & (kp[1:-1, 2:] != key)).sum())
            semi += int(((p[..., 3] > 0) & (p[..., 3] < 1)).sum())
        C[nm + "_isolated"] = iso; C[nm + "_semi_transparent"] = semi
    # 手：右向きの近い手（右手）のドット
    hs = []
    for fi in range(NFRAMES):
        m = D[("right", fi)]["part"] == PART_ID["Right_hand"]
        ys, xs = np.nonzero(m)
        if len(ys):
            hs.append((int(m.sum()), int(xs.max() - xs.min() + 1), int(ys.max() - ys.min() + 1)))
    C["near_hand_right"] = {"dots": [h[0] for h in hs], "w": [h[1] for h in hs], "h": [h[2] for h in hs]}
    R["checks"] = C



# ---------------------------------------------------------------- 塊C：コマの表（PNG）と動く絵（GIF）
def gif_write(path, frames, palette, delays_cs):
    """frames：行が上からの 番号の配列（H×W、0〜len(palette)-1）。くり返し。透明は使わない。"""
    H, W = frames[0].shape
    n = len(palette); k = max(1, int(math.ceil(math.log2(max(n, 2)))))
    size = 1 << k
    pal = list(palette) + [(0, 0, 0)] * (size - n)
    out = bytearray(b"GIF89a")
    out += W.to_bytes(2, "little") + H.to_bytes(2, "little") + bytes([0x80 | ((k - 1) << 4) | (k - 1), 0, 0])
    for c in pal:
        out += bytes(int(v) for v in c)
    out += b"\x21\xFF\x0BNETSCAPE2.0\x03\x01\x00\x00\x00"
    mcs = max(2, k)
    for fr, dl in zip(frames, delays_cs):
        out += b"\x21\xF9\x04" + bytes([0x04]) + int(dl).to_bytes(2, "little") + b"\x00\x00"
        out += b"\x2C" + (0).to_bytes(2, "little") * 2 + W.to_bytes(2, "little") + H.to_bytes(2, "little") + b"\x00"
        out += bytes([mcs])
        data = _lzw(fr.ravel().tolist(), mcs)
        for i in range(0, len(data), 255):
            ch = data[i:i + 255]; out += bytes([len(ch)]) + ch
        out += b"\x00"
    out += b"\x3B"
    with open(path, "wb") as f:
        f.write(out)


def _lzw(idx, mcs):
    """giflib と同じ順の LZW（出したあとに符号の長さを上げる。4095 で clear）。"""
    clear = 1 << mcs; eoi = clear + 1
    st = {"bits": mcs + 1, "next": eoi + 1, "buf": 0, "nb": 0}
    res = bytearray()

    def put(code):
        st["buf"] |= code << st["nb"]; st["nb"] += st["bits"]
        while st["nb"] >= 8:
            res.append(st["buf"] & 0xFF); st["buf"] >>= 8; st["nb"] -= 8
        if st["next"] >= (1 << st["bits"]) and st["bits"] < 12:
            st["bits"] += 1
    d = {}
    put(clear)
    pcode = idx[0]
    for kx in idx[1:]:
        key = (pcode << 8) | kx
        c = d.get(key)
        if c is not None:
            pcode = c; continue
        put(pcode)
        pcode = kx
        if st["next"] >= 4095:
            put(clear); st["next"] = eoi + 1; st["bits"] = mcs + 1; d.clear()
        else:
            d[key] = st["next"]; st["next"] += 1
    put(pcode)
    put(eoi)
    if st["nb"] > 0:
        res.append(st["buf"] & 0xFF)
    return bytes(res)


def stage_c():
    """--tex：絵のフォルダ（Assets/PixelCity/Art/Textures）、--cap：書き出す先（Captures）、--date。"""
    tex = os.path.abspath(A["tex"]); cap = os.path.abspath(A["cap"]); date = A.get("date", "20261212")
    raw = L.load_png(os.path.join(tex, "person_runner3d_raw.png"))
    pix = L.load_png(os.path.join(tex, "person_runner3d_pix.png"))
    p2 = L.load_png(os.path.join(tex, "person_man_2x.png"))
    p1 = L.load_png(os.path.join(tex, "person_man_01.png"))
    right = [3 * NFRAMES + f for f in range(NFRAMES)]
    cell = lambda a, i, c=CELL: a[:, i * c:(i + 1) * c]
    p2r = cell(p2, 3)
    p1r = np.repeat(np.repeat(cell(p1, 3, 64), 2, 0), 2, 1)     # 1倍の人物は 2倍に（同じ m の大きさ）
    allc = [cell(raw, i) for i in right] + [cell(pix, i) for i in right] + [p2r, p1r]
    occ = np.zeros((CELL, CELL), dtype=bool)
    for c in allc:
        occ |= c[..., 3] > 0.5
    ys = np.nonzero(occ.any(1))[0]; xs = np.nonzero(occ.any(0))[0]
    y1 = min(CELL, ys.max() + 3); x0 = max(0, xs.min() - 2); x1 = min(CELL, xs.max() + 3)
    crop = lambda c: c[0:y1, x0:x1]
    K = 4
    bg = np.array([0.80, 0.80, 0.80], dtype=np.float32)
    def flat(c):
        a = c[..., 3:4]
        return c[..., :3] * a + bg * (1 - a)
    def big(c):
        return np.repeat(np.repeat(flat(crop(c)), K, 0), K, 1)
    gap = np.ones(((y1) * K, 8, 3), dtype=np.float32) * 0.55     # コマの間の区切り（濃い灰）
    def row(cells):
        parts = []
        for i, c in enumerate(cells):
            if i:
                parts.append(gap)
            parts.append(big(c))
        return np.concatenate(parts, 1)
    top = row([cell(raw, i) for i in right] + [p2r])
    bot = row([cell(pix, i) for i in right] + [p1r])
    sep = np.ones((8, top.shape[1], 3), dtype=np.float32) * 0.55
    img = np.concatenate([bot, sep, top], 0)    # 行は下から（上の段＝3Dそのまま）
    path1 = os.path.join(cap, "%s_AIの形の試し_キャラの走り_コマの表_真横10コマ_上3Dそのまま_下3Dドット絵_右端今の人物_4倍.png" % date)
    L.save_png(path1, img)
    R["table"] = {"path": os.path.basename(path1), "size": [int(img.shape[1]), int(img.shape[0])], "crop_cols": [int(x0), int(x1)], "crop_rows_from_bottom": [0, int(y1)], "scale": K}
    # 動く絵：3Dドット絵の真横（実際の速さ）＋ 今の人物（2倍の細かさ、右向き。動きの絵は無いので立った姿のまま）
    frames_rgb = []
    for i in right:
        f = np.concatenate([big(cell(pix, i)), gap, big(p2r)], 1)[::-1]   # 上から
        frames_rgb.append(np.clip(np.round(f * 255), 0, 255).astype(np.int32))
    keys = [fr[..., 0] * 65536 + fr[..., 1] * 256 + fr[..., 2] for fr in frames_rgb]
    uniq = np.unique(np.concatenate([k.ravel() for k in keys]))
    assert len(uniq) <= 256, "色が 256 を超える：%d" % len(uniq)
    palette = [((u >> 16) & 255, (u >> 8) & 255, u & 255) for u in uniq.tolist()]
    lut = {u: i for i, u in enumerate(uniq.tolist())}
    idx = [np.searchsorted(uniq, k).astype(np.int32) for k in keys]
    delays = [6, 6, 7, 6, 6, 7, 6, 6, 7, 6]     # 合わせて 0.63秒（1回り 0.633秒。GIF は 1/100秒きざみ）
    path3 = os.path.join(cap, "%s_AIの形の試し_キャラの走り_動く絵_3Dドット絵の真横_実際の速さ_右に今の人物（2倍の細かさ・立った姿）_4倍.gif" % date)
    gif_write(path3, idx, palette, delays)
    R["gif"] = {"path": os.path.basename(path3), "size": [int(idx[0].shape[1]), int(idx[0].shape[0])], "colours": len(palette), "delays_cs": delays, "bytes": os.path.getsize(path3)}
    L.log("コマの表 %s、動く絵 %s" % (R["table"]["size"], R["gif"]))
    write()



def gif_write_rects(path, W, H, frames, palette, delays_cs):
    """frames：(x0, y0, 番号の配列 h×w〔行は上から〕)。1枚目は全体。2枚目からは変わった所だけ（前の絵を残す＝disposal 1）。くり返し。"""
    n = len(palette); k = max(1, int(math.ceil(math.log2(max(n, 2)))))
    size = 1 << k
    pal = list(palette) + [(0, 0, 0)] * (size - n)
    out = bytearray(b"GIF89a")
    out += W.to_bytes(2, "little") + H.to_bytes(2, "little") + bytes([0x80 | ((k - 1) << 4) | (k - 1), 0, 0])
    for c in pal:
        out += bytes(int(v) for v in c)
    out += b"\x21\xFF\x0BNETSCAPE2.0\x03\x01\x00\x00\x00"
    mcs = max(2, k)
    for (x0, y0, fr), dl in zip(frames, delays_cs):
        h, w = fr.shape
        out += b"\x21\xF9\x04" + bytes([0x04]) + int(dl).to_bytes(2, "little") + b"\x00\x00"
        out += b"\x2C" + int(x0).to_bytes(2, "little") + int(y0).to_bytes(2, "little") + w.to_bytes(2, "little") + h.to_bytes(2, "little") + b"\x00"
        out += bytes([mcs])
        data = _lzw(fr.ravel().tolist(), mcs)
        for i in range(0, len(data), 255):
            ch = data[i:i + 255]; out += bytes([len(ch)]) + ch
        out += b"\x00"
    out += b"\x3B"
    with open(path, "wb") as f:
        f.write(out)


def stage_c2():
    """2026-12-13：1人目ドット絵・2人目ドット絵（Running）・2人目ドット絵（Run_03）の、真横（右向き）の10コマ。
    --tex：絵のフォルダ、--cap：書き出す先、--date。コマの表（4倍、ぼかさない。右端に 2人目の前と後ろ）と、動く絵（4倍・実際の速さ・くり返し）。"""
    tex = os.path.abspath(A["tex"]); cap = os.path.abspath(A["cap"]); date = A.get("date", "20261213")
    p1 = L.load_png(os.path.join(tex, "person_runner3d_pix.png"))
    p2 = L.load_png(os.path.join(tex, "person_runner3d_anime_pix.png"))
    p3 = L.load_png(os.path.join(tex, "person_runner3d_anime_run03_pix.png"))
    right = [3 * NFRAMES + f for f in range(NFRAMES)]
    cell = lambda a, i: a[:, i * CELL:(i + 1) * CELL]
    front2, back2 = cell(p2, 0), cell(p2, NFRAMES)
    allc = [cell(p, i) for p in (p1, p2, p3) for i in right] + [front2, back2]
    occ = np.zeros((CELL, CELL), dtype=bool)
    for c in allc:
        occ |= c[..., 3] > 0.5
    ys = np.nonzero(occ.any(1))[0]; xs = np.nonzero(occ.any(0))[0]
    y1 = min(CELL, ys.max() + 3); x0 = max(0, xs.min() - 2); x1 = min(CELL, xs.max() + 3)
    crop = lambda c: c[0:y1, x0:x1]
    K = 4
    bg = np.array([0.80, 0.80, 0.80], dtype=np.float32)
    def flat(c):
        a = c[..., 3:4]
        return c[..., :3] * a + bg * (1 - a)
    big = lambda c: np.repeat(np.repeat(flat(crop(c)), K, 0), K, 1)
    gap = np.ones((y1 * K, 8, 3), dtype=np.float32) * 0.55
    wide = np.ones((y1 * K, 24, 3), dtype=np.float32) * 0.40     # 右端（前と後ろ）の前の区切り
    blank = np.ones((y1 * K, (x1 - x0) * K, 3), dtype=np.float32) * bg
    def row(cells, extra):
        parts = []
        for i, c in enumerate(cells):
            if i:
                parts.append(gap)
            parts.append(big(c))
        parts += [wide, extra]
        return np.concatenate(parts, 1)
    r1 = row([cell(p1, i) for i in right], big(front2))
    r2 = row([cell(p2, i) for i in right], big(back2))
    r3 = row([cell(p3, i) for i in right], blank)
    sep = np.ones((8, r1.shape[1], 3), dtype=np.float32) * 0.55
    img = np.concatenate([r3, sep, r2, sep, r1], 0)    # 行は下から（上の段＝1人目）
    path1 = os.path.join(cap, "%s_AIの形の試し_アニメ調のキャラの走り_コマの表_真横10コマ_上1人目ドット絵_中2人目ドット絵Running_下2人目ドット絵Run03_右端2人目の前と後ろ_4倍.png" % date)
    L.save_png(path1, img)
    R["table"] = {"path": os.path.basename(path1), "size": [int(img.shape[1]), int(img.shape[0])], "crop_cols": [int(x0), int(x1)],
                  "crop_rows_from_bottom": [0, int(y1)], "scale": K, "right_end": "上の段：2人目の前（Running の1コマ目）、中の段：2人目の後ろ（同じ）"}
    # 動く絵：3つを横に並べ、実際の速さ。1回り Running 0.633秒・Run_03 0.800秒 → 3.2秒で Run_03 4回り・Running 5回り
    # （GIF は 1/100秒きざみ：Running は 6・7・6・7・6 の順＝1コマ平均 0.064秒、1回り 0.64秒〔実際より 1.1% 遅い〕。Run_03 は 1コマ 0.08秒ちょうど）
    pat = [6, 7, 6, 7, 6]
    ev1 = [0]
    for j in range(5 * NFRAMES - 1):
        ev1.append(ev1[-1] + pat[j % 5])
    ev3 = [8 * j for j in range(4 * NFRAMES)]
    total = 320
    evs = sorted(set(ev1) | set(ev3))
    def frame_at(t):
        i1 = (sum(1 for e in ev1 if e <= t) - 1) % NFRAMES
        i3 = (sum(1 for e in ev3 if e <= t) - 1) % NFRAMES
        f = np.concatenate([big(cell(p1, right[i1])), gap, big(cell(p2, right[i1])), gap, big(cell(p3, right[i3]))], 1)[::-1]
        return np.clip(np.round(f * 255), 0, 255).astype(np.int32)
    rgb = [frame_at(t) for t in evs]
    keys = [fr[..., 0] * 65536 + fr[..., 1] * 256 + fr[..., 2] for fr in rgb]
    uniq = np.unique(np.concatenate([kk.ravel() for kk in keys]))
    assert len(uniq) <= 256, "色が 256 を超える：%d" % len(uniq)
    palette = [((u >> 16) & 255, (u >> 8) & 255, u & 255) for u in uniq.tolist()]
    idx = [np.searchsorted(uniq, kk).astype(np.int32) for kk in keys]
    H_, W_ = idx[0].shape
    frames = [(0, 0, idx[0])]
    for j in range(1, len(idx)):
        dm = idx[j] != idx[j - 1]
        if not dm.any():
            frames.append((0, 0, idx[j][0:1, 0:1])); continue
        yy = np.nonzero(dm.any(1))[0]; xx = np.nonzero(dm.any(0))[0]
        frames.append((int(xx.min()), int(yy.min()), idx[j][yy.min():yy.max() + 1, xx.min():xx.max() + 1]))
    delays = [evs[j + 1] - evs[j] for j in range(len(evs) - 1)] + [total - evs[-1]]
    path3 = os.path.join(cap, "%s_AIの形の試し_アニメ調のキャラの走り_動く絵_真横_左から1人目ドット絵・2人目ドット絵Running・2人目ドット絵Run03_実際の速さ_4倍.gif" % date)
    gif_write_rects(path3, W_, H_, frames, palette, delays)
    R["gif"] = {"path": os.path.basename(path3), "size": [int(W_), int(H_)], "frames": len(frames), "loop_cs": total, "colours": len(palette),
                "running_cycle_s": 0.64, "run03_cycle_s": 0.80, "bytes": os.path.getsize(path3)}
    L.log("コマの表 %s、動く絵 %s" % (R["table"]["size"], R["gif"]))
    write()


def write():
    R["seconds"] = round(time.time() - T0, 1)
    if REPORT:
        os.makedirs(os.path.dirname(REPORT), exist_ok=True)
        with open(REPORT, "w", encoding="utf-8") as f:
            json.dump(R, f, ensure_ascii=False, indent=1)
    L.log("記録：%s（%.1f 秒）" % (REPORT, R["seconds"]))


if __name__ == "__main__":
    if STAGE == "A":
        stage_a()
    elif STAGE == "B":
        stage_b()
    elif STAGE == "C2":
        stage_c2()
    elif STAGE == "C":
        stage_c()
