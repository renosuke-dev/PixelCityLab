# -*- coding: utf-8 -*-
"""
PixelCityLab：車の絵（2026-12-10 塊B-2）。Blender の中（numpy）で作る。
  1. UV：1m＝64ドット、格子を車の向きに（pcl_lib.layout_uv）
  2. 焼き付け（Cycles）：面の役割、位置、法線、AO（車体は地面と車輪も入れて／車輪は車輪だけ。回しても影が回らないように）、
     出っ張りの角（Bevel の法線と本当の法線の差、Pointiness）
  3. 向きによらない陰影：上の面は少し明るく、下へ行くほど少し暗く、すき間とへこみは暗く（AO）、出っ張った角は明るい線
  4. ドット絵の作り：1ドット単位の段（明るさの幅 step ごと）にし、段の境目だけ Bayer 4×4 のディザで混ぜる
  5. 部品の絵（前回の Codex の原案から作った絵）を、3D の位置から投影して重ねる
  6. 細かい色むら、うすい汚れ（下のほうと、車輪のうしろ）、合わせ目の1ドットの線
  色違いは、塗装の色の指定だけ（同じ焼き付けから、色ごとに絵を作る）。
"""
import os, math, json, time
import bpy, bmesh
import numpy as np
from mathutils import Vector
import pcl_lib as L
import car_lib as C

ROLES = C.ROLES; R = C.R


def _img(parts_dir, name):
    a = L.load_png(os.path.join(parts_dir, name + ".png"))
    return a  # H×W×4（下の行から）、sRGB の値


def bake_all(S, objs, W, H, stage):
    body, mirror = objs[0], objs[1]
    wheels = [o for o in objs[2:] if not o.name.startswith("Brake_")]
    brakes = [o for o in objs[2:] if o.name.startswith("Brake_")]
    # 物の種類（焼き付けの緑に入る）：車体 1、ミラー 2、車輪 3、ブレーキ 4（2026-12-10 スポーツ寄りの描き込み）
    body.pass_index = 1; mirror.pass_index = 2
    for o in wheels: o.pass_index = 3
    for o in brakes: o.pass_index = 4
    t0 = time.time()
    # 地面（AO のさえぎりにだけ使う）
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=6.0)
    ground = L.mesh_object("ground", bm, mats=["Under"])
    sc = bpy.context.scene
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    sc.world.light_settings.distance = S.get("ao_dist", 0.6)
    roles = {n: (i + 0.5) / 16.0 for i, n in enumerate(ROLES)}
    car = [body, mirror] + wheels + brakes
    img_role = L.new_image("role", W, H); L.bake_pass(car, img_role, "ROLE", roles=roles)
    img_pos = L.new_image("pos", W, H); L.bake_pass(car, img_pos, "POS")
    img_nrm = L.new_image("nrm", W, H); L.bake_pass(car, img_nrm, "NRM")
    img_edge = L.new_image("edge", W, H); L.bake_pass(car, img_edge, "EDGE", samples=16)
    img_ao = L.new_image("ao", W, H, fill=(1, 1, 1, 0))
    t_ao1 = L.bake_pass([body, mirror], img_ao, "AO", samples=S.get("ao_samples", 48))
    t_ao2 = L.bake_pass(wheels, img_ao, "AO", samples=S.get("ao_samples", 48), hide=[body, mirror, ground] + brakes)
    if brakes:  # ブレーキは、ブレーキだけで焼く（車輪のスポークの影が、回らないブレーキに付かないように）
        t_ao2 += L.bake_pass(brakes, img_ao, "AO", samples=S.get("ao_samples", 48), hide=[body, mirror, ground] + wheels)
    bpy.data.objects.remove(ground, do_unlink=True)
    A = {}
    rr = L.image_array(img_role)
    A["cov"] = rr[..., 3] > 0.5
    A["role"] = np.clip(np.floor(rr[..., 0] * 16.0), 0, len(ROLES) - 1).astype(np.int32)
    A["obj"] = np.clip(np.floor(rr[..., 1] * 16.0 + 0.5), 0, 15).astype(np.int32)
    A["pos"] = L.image_array(img_pos)[..., :3]
    n = L.image_array(img_nrm)[..., :3]
    A["nrm"] = n / np.maximum(1e-6, np.linalg.norm(n, axis=2, keepdims=True))
    e = L.image_array(img_edge)
    A["edge"] = np.clip(1.0 - e[..., 0], 0, 1); A["pointy"] = e[..., 1]
    A["ao"] = np.clip(L.image_array(img_ao)[..., 0], 0, 1)
    # 物の番号（車輪かどうか）：位置から（車輪の円柱の中）
    wmask = np.zeros(A["cov"].shape, dtype=bool)
    for w in wheels:
        c = np.array(tuple(w.location))
        d = A["pos"] - c
        rr2 = d[..., 1] ** 2 + d[..., 2] ** 2
        wmask |= (rr2 <= (S["wheel"]["r"] + 0.01) ** 2) & (np.abs(d[..., 0]) <= S["wheel"]["width"] / 2 + 0.02) & (A["role"] == R["Wheel"])
    A["wheel"] = wmask
    return A, {"bake_s": round(time.time() - t0, 1), "ao_s": round(t_ao1 + t_ao2, 1)}


def shade(S, A):
    """向きによらない陰影（1 が基準の明るさ）。太陽の向きは入れない。"""
    nz = A["nrm"][..., 2]; z = A["pos"][..., 2]
    Hc = max(c[1] for c in S["curves"]["top"])
    s = 1.0 + S.get("sh_up", 0.07) * nz                                   # 上の面は少し明るく、下を向く面は少し暗く
    s *= 1.0 - S.get("sh_low", 0.08) * np.clip(1.0 - (z - 0.2) / (Hc - 0.2), 0, 1)  # 下へ行くほど少し暗く
    ao = A["ao"]
    s *= (1.0 - S.get("sh_ao", 0.55)) + S.get("sh_ao", 0.55) * ao ** 1.4  # すき間とへこみ
    convex = np.clip((A["pointy"] - 0.5) * 5.0, 0, 1) * np.clip(A["edge"] * 8.0, 0, 1)
    s += S.get("sh_edge", 0.12) * convex                                  # 出っ張った角の明るい線
    # 側面の映り込みの上下の帯（★2026-12-10 塊E の描き込み直し）：地平線の高さより上は明るく、下は暗い（上下方向の明暗。太陽の向きは入れない）
    hb = S.get("horizon", 0.0)
    if hb > 0:
        f = C.Shape(S).f
        ys = np.linspace(S["y_rear"], S["y_front"], 400)
        zb = np.interp(A["pos"][..., 1], ys, [f["bottom"](y) for y in ys]); zbelt = np.interp(A["pos"][..., 1], ys, [f["belt"](y) for y in ys])
        zh = zb + S.get("horizon_at", 0.56) * (zbelt - zb)
        side = np.clip((np.abs(A["nrm"][..., 0]) - 0.45) / 0.4, 0, 1)
        dd = (z - zh) / 0.05
        s += hb * side * np.clip(dd, -1, 1)
    return s


def quantize(s, step, width=0.30):
    """1ドット単位の段にし、段の境目（帯の上の width の割合）だけ Bayer 4×4 で次の段と混ぜる。"""
    H, W = s.shape
    lv = s / step
    base = np.floor(lv); frac = lv - base
    t = np.clip((frac - (1.0 - width)) / width, 0, 1)
    up = t > L.bayer(H, W)
    return (base + up) * step


def ramp(col, q, cool=(0.92, 0.96, 1.06), warm=(1.0, 0.98, 0.94)):
    """塗装の色 col（sRGB の値）に、明るさ q を当てる。暗い所は少し青く、明るい所は少し温かい白へ。"""
    col = np.asarray(col, dtype=np.float32)
    q = q[..., None]
    dark = col * q * (1.0 + (1.0 - np.clip(q, 0, 1)) * (np.array(cool) - 1.0) * 2.0)
    lite = col + (np.array(warm) - col) * np.clip(q - 1.0, 0, 1) * 1.6
    return np.where(q < 1.0, dark, lite)


def noise2(x, y, seed=0):
    """位置から決まる、ゆっくり変わるむら（−1〜1）。"""
    return (np.sin(x * 7.1 + seed) * np.sin(y * 5.3 + seed * 1.7) + 0.6 * np.sin(x * 13.7 - y * 11.3 + seed * 3.1)) / 1.6


def hash01(ix, iy, seed=0):
    h = (ix.astype(np.int64) * 73856093) ^ (iy.astype(np.int64) * 19349663) ^ (seed * 83492791)
    h = (h ^ (h >> 13)) * 1274126177
    return ((h ^ (h >> 16)) & 0xFFFF).astype(np.float32) / 65535.0


def decal(out, A, img, center, u, v, n, roles=None, mode="over", depth=0.12, mask_extra=None, flip_u=False):
    """部品の絵 img（下の行から）を、center を中心に、u（絵の右）・v（絵の上）の向きで、1m＝64ドットのまま貼る。
    n の向きを向いた面の画素だけ。mode："over"（絵の色で上書き、透明度で混ぜる）／"tint"（白っぽい所は下の塗装を残す）。"""
    P = A["pos"] - np.array(center, dtype=np.float32)
    ih, iw = img.shape[:2]
    du = (P @ np.array(u, dtype=np.float32)) * 64.0 + iw / 2.0
    dv = (P @ np.array(v, dtype=np.float32)) * 64.0 + ih / 2.0
    dn = P @ np.array(n, dtype=np.float32)
    m = A["cov"] & (du >= 0) & (du < iw) & (dv >= 0) & (dv < ih) & (np.abs(dn) < depth) & ((A["nrm"] @ np.array(n, dtype=np.float32)) > 0.25)
    if roles is not None:
        m &= np.isin(A["role"], [R[r] for r in roles])
    if mask_extra is not None:
        m &= mask_extra
    if not m.any():
        return 0
    iu = np.clip(np.floor(du[m]).astype(int), 0, iw - 1); iv = np.clip(np.floor(dv[m]).astype(int), 0, ih - 1)
    if flip_u:
        iu = iw - 1 - iu
    px = img[iv, iu]
    a = px[:, 3:4]
    if mode == "tint":
        rgb = px[:, :3]; lum = rgb.mean(1); sat = rgb.max(1) - rgb.min(1)
        paintlike = (lum > 0.55) & (sat < 0.14)
        keep = out[m]
        mixed = keep * (1 - a) + rgb * a
        mixed[paintlike] = keep[paintlike] * np.clip(lum[paintlike] / 0.86, 0.75, 1.08)[:, None]
        out[m] = mixed
    else:
        out[m] = out[m] * (1 - a) + px[:, :3] * a
    return int(m.sum())


def compose(S, A, paint_hex, parts_dir, stage_prefix=None):
    """1色ぶんの絵（H×W×3、sRGB の値）。stage_prefix があれば、途中の3枚（陰影だけ・段にした物・部品を重ねた物）も書く。"""
    cov = A["cov"]; role = A["role"]; pos = A["pos"]
    H, W = cov.shape
    paint = L.hexcol(paint_hex)
    s = shade(S, A)
    yy, xx = np.mgrid[0:H, 0:W]
    out = np.zeros((H, W, 3), dtype=np.float32)
    # ---- 面の役割ごとの元の色
    base = {
        "Paint": paint, "Glass": L.hexcol("#2C3A4C"), "Trim": L.hexcol("#26282C"), "Light": L.hexcol("#6E767E"),
        "Bumper": L.hexcol("#2A2C30"), "Wheel": L.hexcol("#2A2B2E"), "Under": L.hexcol("#141517"), "Chrome": L.hexcol("#B4BAC0"),
        "Rim": L.hexcol("#B8BEC6"), "Brake": L.hexcol("#84888C"),
    }
    stage1 = np.zeros_like(out)
    for name, c in base.items():
        m = cov & (role == R[name])
        if not m.any():
            continue
        stage1[m] = ramp(c, s)[m]
    step = S.get("step", 0.045)
    q = quantize(s, step, S.get("dither_w", 0.30))
    stage2 = np.zeros_like(out)
    for name, c in base.items():
        m = cov & (role == R[name])
        if not m.any():
            continue
        stage2[m] = ramp(c, q)[m]
    out[:] = stage2
    # ---- ガラス：暗い色に、空の映り込み（上ほど明るい帯）と、斜めの明るい線（ガラスの質感の絵）
    g = cov & (role == R["Glass"])
    if g.any():
        tile = _img(parts_dir, "mat_glass")
        th, tw = tile.shape[:2]
        # 横の窓は位置（y、z）、前後の窓は（x、z）で、絵を並べる（斜めの線が車の向きにそろう）
        side = np.abs(A["nrm"][..., 0]) > 0.5
        ucoord = np.where(side, pos[..., 1], pos[..., 0]) * 64.0
        vcoord = pos[..., 2] * 64.0 * np.where(side, 1.0, 1.6)
        tu = np.mod(np.floor(ucoord).astype(int), tw); tv = np.mod(np.floor(vcoord).astype(int), th)
        gl = tile[tv, tu, :3]
        f = C.Shape(S).f
        ys = np.linspace(S["y_rear"], S["y_front"], 400)
        wtop = np.interp(pos[..., 1], ys, [f["wintop"](y) for y in ys])
        belt = np.interp(pos[..., 1], ys, [f["belt"](y) for y in ys])
        hgt = np.clip((pos[..., 2] - belt) / np.maximum(0.05, wtop - belt), 0, 1)
        sky = np.clip((hgt - 0.72) / 0.28, 0, 1)                    # 上の 3割：空の映り込み
        sky = np.where(side, sky, np.clip((pos[..., 2] - (f["top"](0.0) - 0.20)) / 0.2, 0, 1) * 0.6)
        glass = gl * (0.85 + 0.15 * A["ao"][..., None])
        glass = glass + (L.hexcol("#8EA6BE") - glass) * (np.floor(sky * 3) / 3 * 0.55)[..., None]
        out[g] = glass[g]
    if stage_prefix:
        L.save_png(stage_prefix + "_1_陰影だけ.png", _fill(stage1, cov))
        L.save_png(stage_prefix + "_2_段とディザ.png", _fill(np.where(g[..., None], out, stage2), cov))
    # ---- 色むら（塗装）：ゆっくり変わる ±3%、細かい ±1.5%
    pm = cov & (role == R["Paint"])
    k = 1.0 + 0.03 * noise2(pos[..., 0] * 2.0 + pos[..., 2], pos[..., 1] * 1.3, 1) + S.get("grain", 0.015) * (hash01(xx, yy, 3) * 2 - 1)
    fl = hash01(xx, yy, 7); k = np.where(fl < S.get("flake", 0.0), k * 1.10, np.where(fl > 1.0 - S.get("flake", 0.0), k * 0.90, k))  # 塗装の細かい明暗の点
    out[pm] *= k[pm][:, None]
    # ---- 合わせ目の1ドットの線（溝の位置。暗い線と、その前の明るい線）
    for sm in S.get("seams", []):
        path, ndir = sm[0], sm[1]
        P = np.array(path); nd = np.array(ndir)
        seg_mask = np.zeros(cov.shape, dtype=bool); hi_mask = np.zeros(cov.shape, dtype=bool)
        for i in range(len(P) - 1):
            a, b = P[i], P[i + 1]
            ab = b - a; L2 = float(ab @ ab)
            if L2 < 1e-8:
                continue
            t = np.clip(((pos - a) @ ab) / L2, 0, 1)
            near = a + t[..., None] * ab
            d = pos - near
            d -= (d @ nd)[..., None] * nd                            # 面に沿った距離（投影の向きを除く）
            dist = np.linalg.norm(d, axis=2)
            seg_mask |= dist < 0.55 / 64.0
            hi_mask |= (dist >= 0.55 / 64.0) & (dist < 1.6 / 64.0) & ((d @ np.cross(ab / math.sqrt(L2), nd)) > 0)
        on = cov & np.isin(role, [R["Paint"], R["Under"]]) & ((A["nrm"] @ nd) > 0.3)
        out[seg_mask & on] *= 0.55
        out[hi_mask & on & ~seg_mask] *= 1.06
    # ---- 窓の下のモール（めっき色の1ドットと、その下の暗い1ドット）
    bmd = S.get("belt_molding")
    if bmd:
        f = C.Shape(S).f
        ys = np.linspace(S["y_rear"], S["y_front"], 400)
        belt = np.interp(pos[..., 1], ys, [f["belt"](y) for y in ys])
        d = belt - pos[..., 2]
        m1 = cov & (role == R["Paint"]) & (np.abs(A["nrm"][..., 0]) > 0.45) & (pos[..., 1] <= bmd["y"][0]) & (pos[..., 1] >= bmd["y"][1])
        out[m1 & (d >= -0.5 / 64) & (d < 1.0 / 64)] = L.hexcol(bmd["color"])
        out[m1 & (d >= 1.0 / 64) & (d < 2.0 / 64)] *= 0.7
    # ---- 車体の線（肩の線・下のプレスの線）：上に明るい1ドット、下に暗い1ドット
    fz = C.Shape(S).f
    ysl = np.linspace(S["y_rear"], S["y_front"], 400)
    for bl in S.get("body_lines", []):
        zl = np.interp(pos[..., 1], ysl, [fz[bl["from"]](y) + bl.get("dz", 0.0) if "from" in bl else bl["z"] for y in ysl])
        d = (pos[..., 2] - zl) * 64.0
        m1 = cov & (role == R["Paint"]) & (np.abs(A["nrm"][..., 0]) > 0.5) & (pos[..., 1] <= bl["y"][0]) & (pos[..., 1] >= bl["y"][1])
        out[m1 & (d >= 0) & (d < 1)] *= bl.get("hi", 1.12)
        out[m1 & (d >= -1) & (d < 0)] *= bl.get("lo", 0.80)
    # ---- 部品の絵
    n_dec = 0
    for rc in S.get("rects", []):
        img = np.ones((max(1, int(round(rc["h"] * 64))), max(1, int(round(rc["w"] * 64))), 4), dtype=np.float32)
        img[..., :3] = L.hexcol(rc["color"])
        img[0, :, :3] *= 0.6; img[-1, :, :3] = np.minimum(1, img[-1, :, :3] * 1.15)  # 下の縁は暗く、上の縁は明るく
        for sx in ((1, -1) if rc.get("mirror", True) and abs(rc["c"][0]) > 1e-6 else (1,)):
            u = np.array(rc["u"], dtype=np.float32); v = np.array(rc["v"], dtype=np.float32); n = np.array(rc["n"], dtype=np.float32)
            if sx < 0:
                u = u * np.array([-1, 1, 1]); v = v * np.array([-1, 1, 1]); n = n * np.array([-1, 1, 1])
            n_dec += decal(out, A, img, (sx * rc["c"][0], rc["c"][1], rc["c"][2]), u, v, n, rc.get("roles"), "over", rc.get("depth", 0.12))
    for d in S.get("decals", []):
        img = _img(parts_dir, d["img"])
        if d.get("strip_red"):
            red = (img[..., 0] > img[..., 1] * 1.6) & (img[..., 0] > 0.35)
            img[red, :3] = img[red, :3].mean(1, keepdims=True) * 0.35
        mirror = d.get("mirror", True) and abs(d["c"][0]) > 1e-6
        for sx in ((1, -1) if mirror else (1,)):
            c = (sx * d["c"][0], d["c"][1], d["c"][2])
            u = np.array(d["u"], dtype=np.float32); v = np.array(d["v"], dtype=np.float32); n = np.array(d["n"], dtype=np.float32)
            if sx < 0:  # 左は右の鏡像（u・v・n の x を反転。左右対称の部品は、そのまま鏡に映した絵になる）
                u = u * np.array([-1, 1, 1]); v = v * np.array([-1, 1, 1]); n = n * np.array([-1, 1, 1])
            n_dec += decal(out, A, img, c, u, v, n, d.get("roles"), d.get("mode", "over"), d.get("depth", 0.12))
    # ---- 車輪：ホイールとタイヤの絵（車輪の中心から。回すと一緒に回る）
    for (ya, r) in S["axles"]:
        for sx in (1, -1):
            wimg = _img(parts_dir, S["wheel"]["sprite"])
            if S["wheel"].get("strip_red"):
                red = (wimg[..., 0] > wimg[..., 1] * 1.6) & (wimg[..., 0] > 0.35)
                wimg[red, :3] = L.hexcol("#3A3C40")
            hw = C.Shape(S).f["hw"](ya) + C.Shape(S).flare(ya)
            x = sx * (hw - S["wheel"]["inset"] - S["wheel"]["width"] / 2)
            cen = (x, ya, S["wheel"]["r"])
            nrm = (sx, 0, 0)
            u = (0, 1, 0) if sx > 0 else (0, -1, 0)
            n_dec += decal(out, A, wimg, cen, u, (0, 0, 1), nrm, ["Wheel"], "over", depth=0.2, mask_extra=A["wheel"])
    # 接地面：溝の絵をまわりの長さに沿って
    tr = _img(parts_dir, S["wheel"]["tread"])
    tm = cov & A["wheel"] & (np.abs(A["nrm"][..., 0]) < 0.5)
    if tm.any():
        th, tw = tr.shape[:2]
        wx = [abs(o) for o in []]
        for (ya, r) in S["axles"]:
            hw = C.Shape(S).f["hw"](ya) + C.Shape(S).flare(ya)
            x0 = hw - S["wheel"]["inset"] - S["wheel"]["width"]
            sel = tm & (np.abs(pos[..., 1] - ya) < r + 0.02)
            ang = np.arctan2(-(pos[..., 1] - ya), pos[..., 2] - S["wheel"]["r"])
            vv = np.mod(np.floor(ang * S["wheel"]["r"] * 64.0).astype(int), th)
            uu = np.clip(np.floor((np.abs(pos[..., 0]) - x0) / S["wheel"]["width"] * tw).astype(int), 0, tw - 1)
            out[sel] = tr[vv[sel], uu[sel], :3] * (0.8 + 0.2 * A["ao"][sel][:, None])
    # ---- うすい汚れ（下のほうと、車輪のうしろ）：位置で決まる粒（ディザの点）
    z = pos[..., 2]
    dirt_amt = np.clip((S.get("dirt_z", 0.46) - z) / 0.24, 0, 1) * S.get("dirt", 0.7)
    for (ya, r) in S["axles"]:
        behind = np.clip(1.0 - np.abs(pos[..., 1] - (ya - r - 0.12)) / 0.28, 0, 1) * np.clip((0.62 - z) / 0.3, 0, 1)
        dirt_amt = np.maximum(dirt_amt, behind * 0.7)
    dirt_amt *= 0.6 + 0.4 * (noise2(pos[..., 1] * 3, z * 9, 5) * 0.5 + 0.5)
    speck = hash01(xx, yy, 11) < dirt_amt * 0.55
    dm = cov & speck & np.isin(role, [R["Paint"], R["Bumper"], R["Trim"]]) & (A["nrm"][..., 2] < 0.6)
    dcol = L.hexcol("#6E604E")
    out[dm] = out[dm] * 0.45 + dcol * 0.55 * (0.7 + 0.3 * A["ao"][dm][:, None])
    if stage_prefix:
        L.save_png(stage_prefix + "_3_部品と汚れ.png", _fill(out, cov))
    return _fill(out, cov), n_dec


def _fill(rgb, cov):
    a, c2 = L.dilate_fill(rgb, cov, steps=6)
    a[~c2] = 0
    return np.clip(a, 0, 1)


def paint_and_export(S, objs, args, log, parts_dir):
    t0 = time.time()
    for ob in objs:
        L.mark_seams(ob, S.get("seam_deg", 50))
    L.unwrap(objs, S.get("unwrap", "CONFORMAL"))
    W, H, uvrec = L.layout_uv(objs, pad=S.get("pad", 3))
    log["uv"] = uvrec
    L.log("UV", W, H, json.dumps(uvrec, ensure_ascii=False))
    A, brec = bake_all(S, objs, W, H, args.get("stagedir"))
    log.update(brec)
    L.log("焼き付け", json.dumps(brec, ensure_ascii=False), "覆った画素", int(A["cov"].sum()))
    tex = {}
    for i, (cname, hexv) in enumerate(S["colors"]):
        stage = os.path.join(args["stagedir"], S["name"] + "_絵の作り") if i == 0 and args.get("stagedir") else None
        if S.get("gloss"):
            import car_gloss as GL
            cache = {}
            def load(n):
                if n not in cache:
                    cache[n] = _img(parts_dir, n)
                return cache[n].copy()
            rgbg, stages = GL.compose_gloss(S, A, hexv, parts_dir, stage, load)
            rgb, nd = _fill(rgbg, A["cov"]), 0
            if stages:
                for k, (nm, im) in enumerate(zip(("1_焼いた面の向き", "2_帯の映り込みを段に", "3_部品を重ねた物"), stages)):
                    L.save_png(stage + "_" + nm + ".png", _fill(im, A["cov"]))
        else:
            rgb, nd = compose(S, A, hexv, parts_dir, stage)
        p = os.path.join(args["texdir"], f'{S["name"]}_{cname}.png')
        L.save_png(p, rgb)
        tex[cname] = os.path.basename(p)
        L.log("絵", cname, hexv, "部品の画素", nd)
    log["textures"] = tex
    log["paint_s"] = round(time.time() - t0, 1)
    L.export_fbx(args["fbx"], objs)
    log["role_tris"] = {o.name: L.role_tris(o) for o in objs}
    L.log("三角形（マテリアルごと）", json.dumps(log["role_tris"], ensure_ascii=False))
